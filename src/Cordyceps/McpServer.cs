using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Cordyceps.Core;
using Cordyceps.Prompts;
using Cordyceps.Resources;
using Rhino;

namespace Cordyceps
{
    /// <summary>
    /// MCP Server using HttpListener with Streamable HTTP transport.
    /// Implements the MCP 2025-06-18 specification with stateless mode.
    /// Discovers tools via reflection on [McpServerTool] attributes.
    /// </summary>
    public class McpServer : IDisposable
    {
        // Configuration constants
        private const int DEFAULT_PORT = 26930; // Hyperceps (the original Cordyceps uses 26929)
        private const int SHUTDOWN_TIMEOUT_SECONDS = 2;

        private LocalMcpHttp _listener;
        private CancellationTokenSource _cts;
        private Task _listenerTask;
        private int _port;
        // volatile: written on the UI thread (Start) and nulled by Stop()'s background teardown
        // task, read once (captured into a local, null-guarded) on HTTP worker threads.
        private volatile GrasshopperContext _context;
        private readonly List<ToolInfo> _tools = new List<ToolInfo>();
        // In-flight request handlers, tracked so Stop() can drain them before tearing down
        // shared state instead of detaching them mid-request.
        private readonly Core.InFlightRequests _inFlight = new Core.InFlightRequests();
        private bool _disposed;
        private DateTime _startTime;

        /// <summary>
        /// Cached so publish and withdraw hand the status registry the SAME delegate instance —
        /// the registry compares by reference, and converting a method group creates a fresh
        /// delegate every time, which would leave a stopped server's provider registered forever.
        /// </summary>
        private readonly Func<Core.StatusInputs> _statusProvider;

        public McpServer()
        {
            _statusProvider = CurrentStatusInputs;
        }

        /// <summary>
        /// Lifecycle single source of truth (MCP-9F3Q). All lifecycle reads and writes go
        /// through this field; <see cref="IsRunning"/> is derived from it. Written on the UI
        /// thread (Start, and Stop's synchronous half) and by Stop()'s background teardown task
        /// (the final Stopped transition); read from worker threads — hence volatile.
        /// </summary>
        private volatile Core.ServerState _state = Core.ServerState.Stopped;

        /// <summary>
        /// Current lifecycle state of the server.
        /// </summary>
        public Core.ServerState State => _state;

        /// <summary>
        /// Whether the server is currently running (derived from <see cref="State"/>)
        /// </summary>
        public bool IsRunning => _state == Core.ServerState.Running;

        /// <summary>
        /// Actionable reason the last <see cref="Start"/> failed (e.g. the port is held by another
        /// application), or <c>null</c> if the server started cleanly. Lets the host component
        /// surface a real cause instead of a bare "NOT RUNNING".
        /// </summary>
        public string StartError { get; private set; }

        /// <summary>
        /// Thread-safe activity counters. <see cref="RecordCommand"/> runs on concurrent HTTP
        /// worker threads while the status/health readers run elsewhere, so the counter and
        /// last-command label go through <see cref="Core.CommandStats"/> rather than unsynchronized
        /// fields (which lost increments and risked stale reads).
        /// </summary>
        private readonly Core.CommandStats _commandStats = new Core.CommandStats();

        /// <summary>Hyperceps: suggests gh_batch after repeated single-step edits.</summary>
        private readonly Core.SingleStepNudge _nudge = new Core.SingleStepNudge();

        /// <summary>
        /// Total number of commands received
        /// </summary>
        public int CommandCount => _commandStats.Count;

        /// <summary>
        /// Last command received (type and timestamp)
        /// </summary>
        public string LastCommand => _commandStats.Last;

        /// <summary>
        /// Current port the server is listening on
        /// </summary>
        public int Port => _port;

        /// <summary>
        /// Start the MCP server on the specified port
        /// </summary>
        public void Start(int port = DEFAULT_PORT)
        {
            if (!Core.ServerStateTransitions.CanStart(_state))
            {
                Core.DebugLog.WriteLine($"MCP server Start() ignored: state is {_state}", "INFO", 1);
                return;
            }

            _state = Core.ServerState.Starting;
            _port = port;
            _cts = new CancellationTokenSource();
            StartError = null;

            try
            {
                // Create context for tool execution
                _context = new GrasshopperContext();

                // Discover tools from assembly
                DiscoverTools();
                Core.DebugLog.WriteLine($"Discovered {_tools.Count} tools", "INFO", 1);

                var listener = _listener = new LocalMcpHttp(port, HealthJson, DispatchMethodAsync);
                var token = _cts.Token;
                _listenerTask = Task.Run(() => listener.ListenAsync(_inFlight, token), token);

                _state = Core.ServerState.Running;
                _startTime = DateTime.UtcNow;

                // Publish our counters so tool classes, which hold no server reference, can report
                // the Cordyceps layer of the status block without a back-reference into this type.
                Core.SolverState.Shared.PublishServerSnapshot(_statusProvider);

                Core.DebugLog.WriteLine($"MCP server started on http://127.0.0.1:{_port}/mcp", "INFO", 0);
            }
            catch (Exception ex) // prawduct:allow prawduct/broad-except -- startup boundary: any failure (bind/reflection) must leave the server cleanly not-running with an actionable reason, never crash the host component's solve
            {
                // Surface an actionable reason so the host component can show *why* the server is
                // not running rather than a bare "NOT RUNNING". A bind failure (port held by a
                // non-Cordyceps process) arrives as HttpListenerException.
                StartError = ex is HttpListenerException
                    ? $"MCP server could not start on port {port}: {ex.Message}. The port may be in use by another application — choose a different port (the HttpPort input) or close the process holding it."
                    : $"MCP server failed to start on port {port}: {ex.Message}";

                Core.DebugLog.WriteLine($"Failed to start MCP server: {ex.Message}", "ERROR", 0);
                Core.DebugLog.WriteLine($"Stack trace: {ex.StackTrace}", "ERROR", 1);
                _cts?.Dispose();
                _cts = null;
                _listener?.Dispose();
                _listener = null;
                _context = null; // Failed carries the same no-live-plumbing invariant as Stopped
                _state = Core.ServerState.Failed;
            }
        }

        /// <summary>
        /// Stop the MCP server. The synchronous half (listener cancel/close) frees the port
        /// before returning so a replacement server can bind immediately; the in-flight-handler
        /// drain and final teardown run on a background task (see MCP-3D8V below). After this
        /// returns the state is <see cref="Core.ServerState.Stopping"/> until the drain
        /// completes, then <see cref="Core.ServerState.Stopped"/>.
        /// </summary>
        public void Stop()
        {
            if (!Core.ServerStateTransitions.CanStop(_state)) return;

            _state = Core.ServerState.Stopping;
            Core.DebugLog.WriteLine($"Stopping MCP server (port {_port})...", "INFO", 1);

            try
            {
                _cts?.Cancel();
                _listener?.Dispose();
            }
            catch (Exception ex) // prawduct:allow prawduct/broad-except -- teardown boundary: a listener stop/close failure must never throw into the host component's solve; log and continue so the background teardown still releases state
            {
                Core.DebugLog.WriteLine($"Error stopping server: {ex.Message}", "ERROR", 0);
            }

            // Hand the disposable pieces to the background task and clear the fields now, so a
            // half-torn-down server never presents live-looking plumbing.
            var cts = _cts;
            var listenerTask = _listenerTask;
            _cts = null;
            _listener = null;
            _listenerTask = null;

            // Drain OFF the calling thread (MCP-3D8V). Stop() is invoked on the UI thread (the
            // component's port-change, RemovedFromDocument, and DocumentContextChanged paths),
            // while an in-flight handler is typically a worker blocked in RhinoApp.InvokeAndWait
            // waiting for that same UI thread — so a synchronous drain here could never succeed
            // for exactly the handlers it protects and stalled the UI for the full budget.
            // Returning first lets the blocked handler's UI work run, so the drain genuinely
            // observes handlers finishing against a still-valid context; only then is the
            // context released. A handler that outlives the budget is detached; it reads the
            // context defensively (see HandleToolCallAsync) and the document-lock timeout
            // bounds any wedged work, so the background wait stays finite.
            Task.Run(() =>
            {
                try
                {
                    try { listenerTask?.Wait(TimeSpan.FromSeconds(SHUTDOWN_TIMEOUT_SECONDS)); }
                    catch (AggregateException ex)
                    {
                        Core.DebugLog.WriteLine($"Shutdown exception (expected): {ex.InnerException?.Message}", "DEBUG", 1);
                    }

                    if (_inFlight.DrainWithin(TimeSpan.FromSeconds(SHUTDOWN_TIMEOUT_SECONDS)))
                        Core.DebugLog.WriteLine($"Shutdown (port {_port}): all in-flight requests drained", "DEBUG", 1);
                    else
                        Core.DebugLog.WriteLine($"Shutdown (port {_port}): {_inFlight.Count} request(s) still in flight after {SHUTDOWN_TIMEOUT_SECONDS}s; detaching", "WARN", 1);
                }
                catch (Exception ex) // prawduct:allow prawduct/broad-except -- background teardown: an unexpected failure here would otherwise vanish as an unobserved task exception; log it, then let finally release state regardless
                {
                    Core.DebugLog.WriteLine($"Shutdown (port {_port}): background teardown error: {ex.Message}", "ERROR", 0);
                }
                finally
                {
                    // State transition BEFORE disposal: if Dispose ever threw, the instance
                    // must not be left stuck in Stopping with the context still pinned.
                    _context = null;
                    // Only withdraws if we are still the published provider, so a replacement
                    // server that started meanwhile keeps reporting.
                    Core.SolverState.Shared.ClearServerSnapshot(_statusProvider);
                    _state = Core.ServerState.Stopped;
                    Core.DebugLog.WriteLine($"MCP server (port {_port}) stopped", "INFO", 0);
                    cts?.Dispose();
                }
            });
        }

        /// <summary>
        /// Discover tools via reflection on [McpServerTool] attributes
        /// </summary>
        private void DiscoverTools()
        {
            _tools.Clear();
            var assembly = Assembly.GetExecutingAssembly();

            foreach (var type in assembly.GetTypes())
            {
                // Look for types with [McpServerToolType] attribute
                var toolTypeAttr = type.GetCustomAttribute<McpServerToolTypeAttribute>();
                if (toolTypeAttr == null) continue;

                foreach (var method in type.GetMethods(BindingFlags.Public | BindingFlags.Instance))
                {
                    var toolAttr = method.GetCustomAttribute<McpServerToolAttribute>();
                    if (toolAttr == null) continue;

                    var descAttr = method.GetCustomAttribute<DescriptionAttribute>();
                    var toolName = ConvertToSnakeCase(method.Name);

                    var parameters = new List<ToolParameter>();
                    foreach (var param in method.GetParameters())
                    {
                        var paramDesc = param.GetCustomAttribute<DescriptionAttribute>();
                        parameters.Add(new ToolParameter
                        {
                            Name = param.Name,
                            Description = paramDesc?.Description ?? "",
                            Type = GetJsonType(param.ParameterType),
                            IsRequired = !param.HasDefaultValue
                        });
                    }

                    // Hyperceps: a tool with nested JSON arguments publishes its own schema.
                    var schemaAttr = method.GetCustomAttribute<Core.McpInputSchemaAttribute>();

                    _tools.Add(new ToolInfo
                    {
                        Name = toolName,
                        Description = descAttr?.Description ?? "",
                        DeclaringType = type,
                        Method = method,
                        Parameters = parameters,
                        InputSchema = schemaAttr == null ? (JsonElement?)null : Core.McpInputSchema.Load(assembly, schemaAttr.ResourceName)
                    });
                }
            }
        }

        // The PascalCase -> snake_case tool-name mapping lives in Core.McpNaming (host-free,
        // unit-tested there — the real tool names are pinned as a contract in Cordyceps.Tests).
        private static string ConvertToSnakeCase(string name) => Core.McpNaming.ToSnakeCase(name);

        private static string GetJsonType(Type type) => Core.JsonTypeConverter.GetJsonType(type);

        // Use only cached status: the UI thread may be busy solving.
        private string HealthJson()
        {
            var status = Core.SolverState.Shared.Derive(CurrentStatusInputs());

            var health = new Newtonsoft.Json.Linq.JObject
            {
                // "ok" means the HTTP endpoint answered. Whether the HOST is healthy is the
                // three-layer block below — conflating the two is what made a wedged Rhino
                // indistinguishable from a healthy one.
                ["status"] = "ok",
                ["server"] = "Hyperceps MCP",
                ["transport"] = "streamable-http",
                ["toolCount"] = _tools.Count,
                ["commandCount"] = status.CommandCount,
                ["uptimeSeconds"] = status.UptimeSeconds,
                ["activeDocument"] = status.DocumentName,
                ["host"] = Core.StatusEnvelope.ToFullJson(status),
            };

            return health.ToString(Newtonsoft.Json.Formatting.None);
        }

        /// <summary>
        /// Dispatch a JSON-RPC method
        /// </summary>
        private async Task<object> DispatchMethodAsync(string method, JsonElement paramsEl)
        {
            switch (method)
            {
                case "initialize":
                    return HandleInitialize();
                case "initialized":
                case "notifications/initialized":
                    return new { };
                case "tools/list":
                    return HandleToolsList();
                case "tools/call":
                    return await HandleToolCallAsync(paramsEl);
                case "resources/list":
                    return HandleResourcesList();
                case "resources/read":
                    return HandleResourcesRead(paramsEl);
                case "prompts/list":
                    return HandlePromptsList();
                case "prompts/get":
                    return HandlePromptsGet(paramsEl);
                case "ping":
                    return new { };
                default:
                    throw new Exception($"Unknown method: {method}");
            }
        }

        private object HandleInitialize()
        {
            // Informational, not assembly, version: the assembly version drops the pre-release tag,
            // so every 1.5.0 pre-release reports an identical 1.5.0.0 and a tester cannot confirm
            // which build they are on — the thing pre-releases exist to let them do.
            var assembly = Assembly.GetExecutingAssembly();
            var informational = assembly
                .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
            var version = BuildVersion.Describe(informational, assembly.GetName().Version);
            return new
            {
                protocolVersion = "2025-06-18",
                capabilities = new
                {
                    tools = new { },
                    resources = new { subscribe = false, listChanged = false },
                    prompts = new { listChanged = false }
                },
                serverInfo = new { name = "hyperceps", version },
                instructions = GetServerInstructions(version)
            };
        }

        private string GetServerInstructions(string version)
        {
            // Hyperceps: the note lives in Core/ServerNote (kept under Claude Code's 4,096-character
            // limit, unit-tested); it opens with name, version and the guide (Core/SkillPairing).
            return ServerNote.Text(version);
        }

        private object HandleToolsList()
        {
            var tools = _tools.Select(t => new
            {
                name = t.Name,
                description = t.Description,
                inputSchema = t.InputSchema.HasValue ? (object)t.InputSchema.Value : new
                {
                    type = "object",
                    properties = t.Parameters.ToDictionary(
                        p => p.Name,
                        p => new { type = p.Type, description = p.Description }
                    ),
                    required = t.Parameters.Where(p => p.IsRequired).Select(p => p.Name).ToArray()
                }
            }).ToList();

            return new { tools };
        }

        private async Task<object> HandleToolCallAsync(JsonElement paramsEl)
        {
            var name = paramsEl.GetProperty("name").GetString();
            var arguments = paramsEl.TryGetProperty("arguments", out var a) ? a : default;

            // Capture the context once. Stop() releases _context during teardown; a handler still
            // in flight then would otherwise hand a null context to the tool and NRE. Capturing a
            // local (the field read is atomic) and guarding it turns that race into a clean,
            // structured "shutting down" result.
            var ctx = _context;
            if (ctx == null)
            {
                var shuttingDown = Core.McpResultFormatter.FormatExceptionResult(
                    new InvalidOperationException("MCP server is shutting down; the request was not processed."));
                return new
                {
                    content = new[] { new { type = "text", text = WithStatus(shuttingDown) } },
                    isError = true
                };
            }

            // Unknown tool stays a protocol error (the client addressed a tool that doesn't
            // exist); everything past this point concerns a KNOWN tool, so failures become
            // structured {success:false} tool results instead.
            var tool = _tools.FirstOrDefault(t => t.Name == name);
            if (tool == null)
                throw new Exception($"Unknown tool: {name}");

            var action = arguments.ValueKind == JsonValueKind.Object && arguments.TryGetProperty("action", out var actionEl)
                && actionEl.ValueKind == JsonValueKind.String ? actionEl.GetString() : null;
            RecordCommand(tool.Name);
            Core.DebugLog.WriteLine($"Tool call: {tool.Name}", "INFO", 1);
            var timer = System.Diagnostics.Stopwatch.StartNew();
            object result;
            try
            {
                // Create tool instance (all tool classes take GrasshopperContext)
                var instance = Activator.CreateInstance(tool.DeclaringType, ctx);

                // Build method arguments
                var methodParams = tool.Method.GetParameters();
                var args = new object[methodParams.Length];

                for (int i = 0; i < methodParams.Length; i++)
                {
                    var param = methodParams[i];
                    if (arguments.ValueKind == JsonValueKind.Object &&
                        arguments.TryGetProperty(param.Name, out var argVal))
                    {
                        args[i] = ConvertJsonValue(argVal, param.ParameterType);
                    }
                    else if (param.HasDefaultValue)
                    {
                        args[i] = param.DefaultValue;
                    }
                    else
                    {
                        // Required parameter is missing - throw a clear error
                        throw new InvalidOperationException($"Missing required parameter: {param.Name}");
                    }
                }

                // Invoke the tool method
                result = tool.Method.Invoke(instance, args);

                // Handle async methods
                if (result is Task task)
                {
                    await task;
                    var resultProperty = task.GetType().GetProperty("Result");
                    result = resultProperty?.GetValue(task);
                }
            }
            catch (Exception ex) // prawduct:allow prawduct/broad-except -- tool-invocation boundary: any failure for a KNOWN tool (construction, argument coercion, missing required param, tool body) must become a structured {success:false} result, not a JSON-RPC protocol error (project error-handling contract)
            {
                // Host exception messages can contain code, paths and project data.
                var cause = ex is TargetInvocationException && ex.InnerException != null ? ex.InnerException : ex;
                Core.DebugLog.WriteLine($"Tool '{name}': {cause.GetType().Name}", "WARN", 1);
                var errorText = Core.McpResultFormatter.FormatExceptionResult(ex);
                return new
                {
                    // A failure is exactly when the caller most needs to know whether the host was
                    // busy, wedged, or fine — so the status block rides on errors too.
                    content = new[] { new { type = "text", text = WithStatus(errorText) } },
                    isError = true
                };
            }

            // Format as MCP tool result. isError reflects the tool's own success flag
            // (see Core.McpResultFormatter) so clients see a failed tool result as an error.
            // Status is folded in FIRST so isError is computed from the payload the caller
            // actually receives.
            // Hyperceps: a one-line gh_batch suggestion after repeated single-step edits.
            var nudged = Core.SingleStepNudge.AddTo(result?.ToString() ?? "", _nudge.Observe(name, action));

            var resultText = WithStatus(nudged);
            // Hyperceps: the reply's size in the log (Core/ReplyLog), for clients without transcripts.
            var topic = arguments.ValueKind == JsonValueKind.Object && arguments.TryGetProperty("topic", out var topicEl)
                && topicEl.ValueKind == JsonValueKind.String ? topicEl.GetString() : null;
            Core.DebugLog.WriteLine(Core.ReplyLog.Line(tool.Name, action, topic, resultText.Length, timer.ElapsedMilliseconds), "INFO", 2);
            return new
            {
                content = new[] { new { type = "text", text = resultText } },
                isError = Core.McpResultFormatter.IsErrorResult(resultText)
            };
        }

        /// <summary>
        /// The single choke point where every tool result gains its compact status block. Doing it
        /// here rather than in each tool is what makes the block always-on: 19 tool files cannot
        /// drift out of sync with one they never mention.
        ///
        /// <para>Never throws and never blocks. It reads only cached liveness state — no marshaling
        /// to the UI thread, no document lock — and any failure returns the original result
        /// untouched, because a diagnostic that can break a tool result is worse than no
        /// diagnostic.</para>
        /// </summary>
        private string WithStatus(string resultText)
        {
            try
            {
                return Core.StatusEnvelope.InjectCompact(resultText, Core.SolverState.Shared.Derive());
            }
            catch (Exception ex) // prawduct:allow prawduct/broad-except -- the status block is advisory: whatever goes wrong deriving or injecting it, the caller must still receive the tool's own result
            {
                Core.DebugLog.WriteLine($"Status injection failed: {ex.Message}", "WARN", 1);
                return resultText;
            }
        }

        /// <summary>
        /// This server's own counters for the Cordyceps layer of the status block. Reads volatile
        /// fields only — it is invoked on HTTP worker threads while answering, so it must stay
        /// allocation-cheap and lock-free.
        /// </summary>
        private Core.StatusInputs CurrentStatusInputs()
        {
            var running = _state == Core.ServerState.Running;
            return new Core.StatusInputs
            {
                ServerListening = running,
                Port = _port,
                InFlightRequests = _inFlight.Count,
                UptimeSeconds = running ? (int)(DateTime.UtcNow - _startTime).TotalSeconds : 0,
                CommandCount = CommandCount,
            };
        }

        /// <summary>
        /// Handle resources/list request
        /// </summary>
        private object HandleResourcesList()
        {
            var resources = ResourceRegistry.Instance.ListResources();
            return new { resources };
        }

        /// <summary>
        /// Handle resources/read request
        /// </summary>
        private object HandleResourcesRead(JsonElement paramsEl)
        {
            var uri = paramsEl.TryGetProperty("uri", out var u) ? u.GetString() : null;

            if (string.IsNullOrEmpty(uri))
            {
                throw new Exception("Resource URI is required");
            }

            var content = ResourceRegistry.Instance.ReadResource(uri);

            if (content == null)
            {
                throw new Exception($"Resource not found: {uri}");
            }

            return new
            {
                contents = new[]
                {
                    new
                    {
                        uri = content.Uri,
                        mimeType = content.MimeType,
                        text = content.Text
                    }
                }
            };
        }

        /// <summary>
        /// Handle prompts/list request
        /// </summary>
        private object HandlePromptsList()
        {
            var prompts = PromptRegistry.Instance.ListPrompts();
            return new { prompts };
        }

        /// <summary>
        /// Handle prompts/get request
        /// </summary>
        private object HandlePromptsGet(JsonElement paramsEl)
        {
            var name = paramsEl.TryGetProperty("name", out var n) ? n.GetString() : null;

            if (string.IsNullOrEmpty(name))
            {
                throw new Exception("Prompt name is required");
            }

            // Extract arguments if provided
            var arguments = new Dictionary<string, string>();
            if (paramsEl.TryGetProperty("arguments", out var argsEl) && argsEl.ValueKind == JsonValueKind.Object)
            {
                foreach (var prop in argsEl.EnumerateObject())
                {
                    arguments[prop.Name] = prop.Value.GetString() ?? "";
                }
            }

            var prompt = PromptRegistry.Instance.GetPrompt(name, arguments);

            if (prompt == null)
            {
                throw new Exception($"Prompt not found: {name}");
            }

            return new
            {
                description = prompt.Description,
                messages = new[]
                {
                    new
                    {
                        role = "user",
                        content = new
                        {
                            type = "text",
                            text = prompt.Content
                        }
                    }
                }
            };
        }

        private static object ConvertJsonValue(JsonElement element, Type targetType) => Core.JsonTypeConverter.ConvertJsonValue(element, targetType);

        /// <summary>
        /// Record that a command was executed
        /// </summary>
        public void RecordCommand(string commandType)
        {
            _commandStats.Record($"{commandType} @ {DateTime.Now:HH:mm:ss}");
            CordycepsComponent.RefreshComponent();
        }

        // Helper classes

        private class ToolInfo
        {
            public string Name { get; set; }
            public string Description { get; set; }
            public Type DeclaringType { get; set; }
            public MethodInfo Method { get; set; }
            public List<ToolParameter> Parameters { get; set; }
            /// <summary>Embedded schema from [McpInputSchema], replacing the generated one.</summary>
            public JsonElement? InputSchema { get; set; }
        }

        private class ToolParameter
        {
            public string Name { get; set; }
            public string Description { get; set; }
            public string Type { get; set; }
            public bool IsRequired { get; set; }
        }

        #region IDisposable

        /// <summary>
        /// Dispose resources used by the MCP server
        /// </summary>
        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        /// <summary>
        /// Dispose implementation
        /// </summary>
        protected virtual void Dispose(bool disposing)
        {
            if (_disposed) return;

            if (disposing)
            {
                Stop();
            }

            _disposed = true;
        }

        #endregion
    }

    // Attributes for tool discovery (matching the MCP SDK pattern)

    /// <summary>
    /// Marks a class as containing MCP server tools
    /// </summary>
    [AttributeUsage(AttributeTargets.Class)]
    public class McpServerToolTypeAttribute : Attribute { }

    /// <summary>
    /// Marks a method as an MCP server tool
    /// </summary>
    [AttributeUsage(AttributeTargets.Method)]
    public class McpServerToolAttribute : Attribute { }
}
