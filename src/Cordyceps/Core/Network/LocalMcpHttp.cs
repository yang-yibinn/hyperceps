using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Cordyceps.Core
{
    /// <summary>Checks the loopback connection and HTTP headers before invoking either host callback.</summary>
    internal sealed class LocalMcpHttp : IDisposable
    {
        internal const int MaxBodyBytes = 10 * 1024 * 1024;
        internal const int MaxConcurrent = 8;
        private readonly HttpListener _listener = new();
        private readonly SemaphoreSlim _slots = new(MaxConcurrent);
        private readonly int _port;
        private readonly Func<string> _health;
        private readonly Func<string, JsonElement, Task<object>> _dispatch;
        private readonly TimeSpan _ioTimeout;
        private int _disposed;

        internal LocalMcpHttp(int port, Func<string> health, Func<string, JsonElement, Task<object>> dispatch,
            TimeSpan? ioTimeout = null)
        {
            _port = port;
            _health = health;
            _dispatch = dispatch;
            _ioTimeout = ioTimeout ?? TimeSpan.FromSeconds(15);
            try
            {
                // Never add localhost or a wildcard prefix. HTTP.sys can listen on additional interfaces.
                _listener.Prefixes.Add($"http://127.0.0.1:{port}/");
                _listener.Start();
            }
            catch
            {
                _listener.Close();
                throw;
            }
        }

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
            _listener.Close();
        }

        internal async Task ListenAsync(InFlightRequests inFlight, CancellationToken ct)
        {
            while (!ct.IsCancellationRequested && _listener.IsListening)
            {
                try
                {
                    var context = await _listener.GetContextAsync().ConfigureAwait(false);
                    if (!_slots.Wait(0))
                    {
                        context.Response.KeepAlive = false;
                        context.Response.StatusCode = 503;
                        context.Response.Close();
                        continue;
                    }
                    // A handler owns the slot through dispatch, including any synchronous Rhino work.
                    inFlight.Track(Task.Run(() => HandleAsync(context, ct)));
                }
                catch (ObjectDisposedException) { break; }
                catch (HttpListenerException) when (ct.IsCancellationRequested || !_listener.IsListening) { break; }
                catch (HttpListenerException) { await Task.Delay(50).ConfigureAwait(false); }
            }
        }

        internal static bool IsLocalRequest(IPAddress local, IPAddress peer, int port, string host, string origin)
        {
            if (!IPAddress.Loopback.Equals(local) || peer == null || !IPAddress.IsLoopback(peer)) return false;
            if (!(string.Equals(host, $"127.0.0.1:{port}", StringComparison.Ordinal)
               || string.Equals(host, $"localhost:{port}", StringComparison.OrdinalIgnoreCase))) return false;
            // Native clients normally omit Origin. No cross-origin apps, even on another local port.
            return origin == null || string.Equals(origin, "http://" + host, StringComparison.OrdinalIgnoreCase);
        }

        private int CheckRequest(HttpListenerRequest request)
        {
            if (!IsLocalRequest(request.LocalEndPoint?.Address, request.RemoteEndPoint?.Address, _port,
                    request.Headers["Host"], request.Headers["Origin"])) return 403;

            switch (request.Url?.AbsolutePath)
            {
                case "/":
                case "/health":
                    return request.HttpMethod == "GET" ? 200 : 405;
                case "/mcp":
                    if (request.HttpMethod != "POST") return 405;
                    if (request.ContentLength64 < 0 || request.Headers["Transfer-Encoding"] != null) return 411;
                    if (request.ContentLength64 > MaxBodyBytes) return 413;
                    if (request.ContentLength64 == 0) return 400;
                    if (request.Headers["Content-Encoding"] != null
                        || !MediaTypeHeaderValue.TryParse(request.ContentType, out var type)
                        || !string.Equals(type.MediaType, "application/json", StringComparison.OrdinalIgnoreCase)
                        || (type.CharSet != null && !type.CharSet.Trim('"').Equals("utf-8", StringComparison.OrdinalIgnoreCase)))
                        return 415;
                    return (request.AcceptTypes ?? Array.Empty<string>()).Any(AcceptsJson) ? 200 : 406;
                default:
                    return 404;
            }
        }

        private static bool AcceptsJson(string value) =>
            MediaTypeWithQualityHeaderValue.TryParse(value, out var type) && type.Quality != 0
                && type.MediaType?.ToLowerInvariant() is "application/json" or "application/*" or "*/*";

        private async Task HandleAsync(HttpListenerContext context, CancellationToken ct)
        {
            var request = context.Request;
            var response = context.Response;
            try
            {
                ct.ThrowIfCancellationRequested();
                response.Headers["Cache-Control"] = "no-store";
                response.Headers["X-Content-Type-Options"] = "nosniff";
                int status = CheckRequest(request);
                string body = null;
                if (status == 200)
                {
                    if (request.Url?.AbsolutePath == "/mcp")
                    {
                        // HttpListener streams may ignore cancellation. Bound the wait and abort on timeout.
                        var bytes = new byte[(int)request.ContentLength64];
                        await request.InputStream.ReadExactlyAsync(bytes, ct).AsTask()
                            .WaitAsync(_ioTimeout, ct).ConfigureAwait(false);
                        ct.ThrowIfCancellationRequested();
                        (status, body) = await ProcessAsync(bytes, ct).ConfigureAwait(false);
                    }
                    else body = _health();
                }
                if (status >= 400)
                    response.KeepAlive = false;
                response.StatusCode = status;
                response.ContentLength64 = 0;
                if (body != null)
                {
                    var output = Encoding.UTF8.GetBytes(body);
                    response.ContentType = "application/json";
                    response.ContentLength64 = output.Length;
                    await response.OutputStream.WriteAsync(output, ct).AsTask()
                        .WaitAsync(_ioTimeout, ct).ConfigureAwait(false);
                }
                response.Close();
            }
            catch (Exception) // Bad connections, canceled I/O and timeouts must never leak payloads into host logs.
            {
                response.Abort();
            }
            finally { _slots.Release(); }
        }

        private static bool UniqueObject(JsonElement element)
        {
            if (element.ValueKind != JsonValueKind.Object) return false;
            var keys = new HashSet<string>(StringComparer.Ordinal);
            return element.EnumerateObject().All(p => keys.Add(p.Name));
        }

        private async Task<(int Status, string Body)> ProcessAsync(byte[] bytes, CancellationToken ct)
        {
            try
            {
                using var doc = JsonDocument.Parse(bytes);
                var root = doc.RootElement;
                if (!UniqueObject(root) || !root.TryGetProperty("jsonrpc", out var version) || !version.ValueEquals("2.0")
                    || !root.TryGetProperty("method", out var m) || m.ValueKind != JsonValueKind.String
                    || string.IsNullOrWhiteSpace(m.GetString())
                    || root.TryGetProperty("result", out _) || root.TryGetProperty("error", out _)
                    || (root.TryGetProperty("params", out var p) && !UniqueObject(p))
                    || (root.TryGetProperty("id", out var id)
                        && id.ValueKind is not (JsonValueKind.String or JsonValueKind.Number or JsonValueKind.Null)))
                    return (400, null);

                string method = m.GetString();
                bool notification = JsonRpcEnvelope.IsNotification(root);
                if (method == "tools/call" && (notification || p.ValueKind != JsonValueKind.Object
                    || !p.TryGetProperty("name", out var name) || name.ValueKind != JsonValueKind.String
                    || (p.TryGetProperty("arguments", out var args) && !UniqueObject(args))))
                    return (400, null);

                var responseId = JsonRpcEnvelope.EchoId(root);
                object result = null;
                string error = null;
                ct.ThrowIfCancellationRequested();
                try { result = await _dispatch(method, p).ConfigureAwait(false); }
                catch (Exception) { error = "MCP request failed"; }

                if (notification) return (202, null);
                return (200, JsonRpcEnvelope.Serialize(JsonRpcEnvelope.Build(responseId, result, error, -32603)));
            }
            catch (Exception ex) when (ex is JsonException or InvalidOperationException)
            {
                return (400, null);
            }
        }
    }
}
