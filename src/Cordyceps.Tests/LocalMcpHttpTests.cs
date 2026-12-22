using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Cordyceps.Core;
using Xunit;

namespace Cordyceps.Tests
{
    // Real listener with harmless callbacks. No Rhino, fixed port or project files.
    public class LocalMcpHttpTests
    {
        private sealed class Host : IDisposable
        {
            internal readonly int Port;
            internal readonly HttpClient Client;
            internal readonly LocalMcpHttp Server;
            internal readonly CancellationTokenSource Stop = new();
            internal readonly Task Loop;
            internal readonly InFlightRequests InFlight = new();
            internal int Calls;
            internal Host(Func<Task<object>> callback = null, TimeSpan? timeout = null)
            {
                using var finder = new TcpListener(IPAddress.Loopback, 0);
                finder.Start();
                Port = ((IPEndPoint)finder.LocalEndpoint).Port;
                finder.Stop();
                Client = new HttpClient(new HttpClientHandler { UseProxy = false, AllowAutoRedirect = false })
                    { BaseAddress = new Uri($"http://127.0.0.1:{Port}/"), Timeout = TimeSpan.FromSeconds(8) };
                Server = new LocalMcpHttp(Port,
                    () => { Interlocked.Increment(ref Calls); return "{\"status\":\"ok\"}"; },
                    (method, _) =>
                    {
                        Interlocked.Increment(ref Calls);
                        return callback?.Invoke() ?? Task.FromResult<object>(new { method });
                    }, timeout);
                Loop = Server.ListenAsync(InFlight, Stop.Token);
            }

            internal HttpRequestMessage Request(string path = "/mcp", string body = Ping)
            {
                var req = new HttpRequestMessage(path == "/mcp" ? HttpMethod.Post : HttpMethod.Get, path);
                if (req.Method == HttpMethod.Post)
                    req.Content = new StringContent(body, Encoding.UTF8, "application/json");
                req.Headers.Add("Accept", "application/json, text/event-stream");
                return req;
            }

            internal async Task<string> Send(HttpRequestMessage req, int status)
            {
                using (req)
                using (var response = await Client.SendAsync(req))
                {
                    Assert.Equal(status, (int)response.StatusCode);
                    Assert.False(response.Headers.Contains("Access-Control-Allow-Origin"));
                    Assert.Empty(response.Headers.WwwAuthenticate);
                    Assert.True(response.Headers.CacheControl?.NoStore);
                    var body = await response.Content.ReadAsStringAsync();
                    if (status != 200) Assert.Empty(body);
                    return body;
                }
            }

            public void Dispose()
            {
                Stop.Cancel();
                Server.Dispose();
                Client.Dispose();
                Stop.Dispose();
            }
        }

        private const string Ping = "{\"jsonrpc\":\"2.0\",\"method\":\"ping\",\"id\":42}";

        [Theory]
        [InlineData("127.0.0.1", "127.0.0.1", "127.0.0.1:1234", null, true)]
        [InlineData("127.0.0.1", "127.0.0.1", "LOCALHOST:1234", "http://localhost:1234", true)]
        [InlineData("127.0.0.1", "192.0.2.1", "localhost:1234", null, false)]
        [InlineData("127.0.0.1", "2001:db8::1", "localhost:1234", null, false)]
        [InlineData("192.0.2.1", "127.0.0.1", "localhost:1234", null, false)]
        [InlineData("127.0.0.1", null, "localhost:1234", null, false)]
        [InlineData("127.0.0.1", "127.0.0.1", null, null, false)]
        [InlineData("127.0.0.1", "127.0.0.1", "localhost:1235", null, false)]
        [InlineData("127.0.0.1", "127.0.0.1", "localhost:1234,localhost:1234", null, false)]
        [InlineData("127.0.0.1", "127.0.0.1", "localhost:1234", "", false)]
        [InlineData("127.0.0.1", "127.0.0.1", "localhost:1234", "http://localhost:1234/", false)]
        public void OnlyLoopbackWithExactAuthority(string local, string remote, string host, string origin, bool valid)
        {
            Assert.Equal(valid, LocalMcpHttp.IsLocalRequest(IPAddress.Parse(local),
                remote == null ? null : IPAddress.Parse(remote), 1234, host, origin));
        }

        [Fact]
        public async Task BindsOnlyIpv4LoopbackAndReleasesPortOnStop()
        {
            using var host = new Host();
            var endpoints = IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners().Where(x => x.Port == host.Port);
            Assert.Equal(IPAddress.Loopback, Assert.Single(endpoints).Address);
            host.Stop.Cancel();
            host.Server.Dispose();
            await host.Loop.WaitAsync(TimeSpan.FromSeconds(3));
            using var next = new HttpListener();
            next.Prefixes.Add(host.Client.BaseAddress.AbsoluteUri);
            next.Start();
            Assert.True(next.IsListening);
        }

        [Theory]
        [InlineData("/")]
        [InlineData("/health")]
        [InlineData("/mcp")]
        [InlineData("/missing")]
        public async Task AllRoutesCheckAuthorityAndOriginBeforeDispatch(string path)
        {
            using var host = new Host();
            var foreign = host.Request(path);
            foreign.Headers.Host = "untrusted.example";
            await host.Send(foreign, 403);
            foreach (var origin in new[] { "null", "https://untrusted.example", "http://localhost:7777", "malformed" })
            {
                var request = host.Request(path);
                request.Headers.Add("Origin", origin);
                await host.Send(request, 403);
            }
            var preflight = host.Request(path);
            preflight.Method = HttpMethod.Options;
            preflight.Headers.Add("Origin", "https://untrusted.example");
            await host.Send(preflight, 403);
            Assert.Equal(0, host.Calls);
        }

        [Fact]
        public async Task ExistingClientsCanCheckHealthAndInitializeWithoutCredentials()
        {
            using var host = new Host();
            foreach (var path in new[] { "/", "/health" })
                Assert.Contains("ok", await host.Send(host.Request(path), 200));
            var init = host.Request(body: Ping.Replace("ping", "initialize"));
            Assert.Contains("initialize", await host.Send(init, 200));
            await host.Send(host.Request(body: "{\"jsonrpc\":\"2.0\",\"method\":\"notifications/initialized\"}"), 202);
            Assert.Equal(4, host.Calls);
        }

        [Fact]
        public async Task RejectInvalidRequestsWithoutDispatch()
        {
            using var host = new Host();
            foreach (string json in new[] { "{", "[]", "null", "{}", "{\"method\":\"ping\"}",
                Ping.Replace("42", "true"), Ping.Replace("42", "42,\"id\":43"), Ping.Replace("42", "42,\"params\":[]"),
                "{\"jsonrpc\":\"2.0\",\"method\":\"tools/call\",\"params\":{\"name\":\"example\"}}" })
                await host.Send(host.Request(body: json), 400);

            var text = host.Request();
            text.Content = new StringContent(Ping);
            await host.Send(text, 415);
            var chunked = host.Request();
            chunked.Headers.TransferEncodingChunked = true;
            await host.Send(chunked, 411);
            var oversized = host.Request(body: new string(' ', LocalMcpHttp.MaxBodyBytes + 1));
            oversized.Headers.ExpectContinue = true;
            await host.Send(oversized, 413);
            var noJson = host.Request();
            noJson.Headers.Remove("Accept");
            noJson.Headers.Add("Accept", "text/plain");
            await host.Send(noJson, 406);
            var get = host.Request();
            get.Method = HttpMethod.Get;
            get.Content = null;
            await host.Send(get, 405);
            await host.Send(host.Request("/unknown"), 404);
            Assert.Equal(0, host.Calls);
        }

        [Fact]
        public async Task SlowBodyExpiresBeforeDispatch()
        {
            using var host = new Host(timeout: TimeSpan.FromMilliseconds(250));
            using var client = new TcpClient();
            await client.ConnectAsync(IPAddress.Loopback, host.Port);
            var stream = client.GetStream();
            var head = $"POST /mcp HTTP/1.1\r\nHost: 127.0.0.1:{host.Port}\r\n"
                + "Content-Type: application/json\r\nAccept: application/json\r\nContent-Length: 32\r\n\r\n{";
            await stream.WriteAsync(Encoding.ASCII.GetBytes(head));
            try { Assert.Equal(0, await stream.ReadAsync(new byte[1]).AsTask().WaitAsync(TimeSpan.FromSeconds(4))); }
            catch (IOException) { /* reset is also a closed connection */ }
            Assert.Equal(0, host.Calls);
            await host.Send(host.Request(), 200);
        }

        [Fact]
        public async Task BusyServerRefusesExcessWorkAndReleasesSlots()
        {
            var release = new TaskCompletionSource<object>(TaskCreationOptions.RunContinuationsAsynchronously);
            using var host = new Host(() => release.Task);
            var active = Enumerable.Range(0, LocalMcpHttp.MaxConcurrent).Select(_ => host.Send(host.Request(), 200)).ToArray();
            try
            {
                for (int i = 0; host.Calls < active.Length && i < 200; i++) await Task.Delay(20);
                Assert.Equal(active.Length, host.Calls);
                using var extra = await host.Client.GetAsync("health");
                Assert.Equal(HttpStatusCode.ServiceUnavailable, extra.StatusCode);
                Assert.Equal(active.Length, host.Calls);
            }
            finally { release.SetResult(new { }); }
            await Task.WhenAll(active);
            await host.Send(host.Request(), 200);
        }

        [Fact]
        public async Task NativeClientCanListAndCallToolsOverPlainHttp()
        {
            // Echo the wire input with a dummy callback. No Rhino or actual script execution.
            using var host = new Host();
            var list = await host.Send(host.Request(body: Ping.Replace("ping", "tools/list")), 200);
            Assert.Contains("tools/list", list);
            var call = await host.Send(host.Request(body:
                """{"jsonrpc":"2.0","id":43,"method":"tools/call","params":{"name":"gh_inspect","arguments":{"action":"connection"}}}"""), 200);
            using var result = JsonDocument.Parse(call);
            Assert.Equal(43, result.RootElement.GetProperty("id").GetInt32());
            Assert.Equal("tools/call", result.RootElement.GetProperty("result").GetProperty("method").GetString());
            Assert.Equal(2, host.Calls);
        }

        [Fact]
        public async Task SameOriginIsAllowedButCrossOriginPlainTextIsRejectedBeforeParsing()
        {
            using var host = new Host();
            var local = host.Request();
            local.Headers.Add("Origin", $"http://127.0.0.1:{host.Port}");
            await host.Send(local, 200);
            var foreign = host.Request();
            foreign.Headers.Add("Origin", "https://untrusted.example");
            foreign.Content = new StringContent(Ping);
            await host.Send(foreign, 403);
            Assert.Equal(1, host.Calls);
        }
    }
}
