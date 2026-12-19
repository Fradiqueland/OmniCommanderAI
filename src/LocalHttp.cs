using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using Map = System.Collections.Generic.Dictionary<string, object>;

namespace Omni
{
    // Optional, stateless Streamable HTTP. No listener is started by the UI or stdio mode.
    internal static class LocalHttp
    {
        const string Host = "127.0.0.1:47391";
        const string Origin = "http://" + Host;
        const int Limit = 1024 * 1024;
        static readonly string[] Versions = { "2025-11-25", "2025-06-18", "2025-03-26" };
        static readonly Encoding Utf8 = new UTF8Encoding(false, true);
        static readonly JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = 32 * Limit };

        static object Get(Map map, string field)
        {
            object value;
            return map != null && map.TryGetValue(field, out value) ? value : null;
        }

        static bool Match(string supplied, string expected)
        {
            if (supplied == null || supplied.Length != expected.Length) return false;
            int difference = 0;
            for (int i = 0; i < expected.Length; i++) difference |= supplied[i] ^ expected[i];
            return difference == 0;
        }

        // Make a fresh stdio session for each authorised operation. Never retry interrupted calls.
        static Map Exchange(string method, Map parameters)
        {
            string path = Assembly.GetExecutingAssembly().Location;
            var start = new ProcessStartInfo(path, "--mcp") {
                CreateNoWindow = true, UseShellExecute = false, RedirectStandardInput = true,
                RedirectStandardOutput = true, StandardOutputEncoding = Utf8
            };
            if (Type.GetType("Mono.Runtime") != null) {
                using (var self = Process.GetCurrentProcess()) start.FileName = self.MainModule.FileName;
                start.Arguments = "\"" + path + "\" --mcp";
            }
            start.EnvironmentVariables.Remove("OMNI_MCP_TOKEN");
            start.EnvironmentVariables.Remove("OMNI_HTTP_TOOLS");
            using (var proc = Process.Start(start))
            {
                try
                {
                    var output = proc.StandardOutput.ReadToEndAsync();
                    string init = Json.Serialize(new { jsonrpc = "2.0", id = 1, method = "initialize",
                        @params = new { protocolVersion = Versions[0], capabilities = new {},
                            clientInfo = new { name = "OmniLocal", version = "0.1.0" } } });
                    string call = Json.Serialize(new { jsonrpc = "2.0", id = 2, method, @params = parameters });
                    byte[] data = Utf8.GetBytes(init + "\n{\"jsonrpc\":\"2.0\",\"method\":\"notifications/initialized\"}\n" + call + "\n");
                    var input = proc.StandardInput.BaseStream;
                    if (!input.WriteAsync(data, 0, data.Length).Wait(30000)) throw new TimeoutException();
                    proc.StandardInput.Close();
                    if (!proc.WaitForExit(165000) || proc.ExitCode != 0 || !output.Wait(2000))
                        throw new IOException();
                    using (var reader = new StringReader(output.Result))
                    {
                        if (Get(Json.DeserializeObject(reader.ReadLine()) as Map, "result") == null)
                            throw new IOException();
                        var reply = Json.DeserializeObject(reader.ReadLine()) as Map;
                        if (!Object.Equals(Get(reply, "id"), 2)) throw new IOException();
                        return reply;
                    }
                }
                finally { if (!proc.HasExited) proc.Kill(); }
            }
        }

        static object Error(object id, int code, string message)
        {
            return new { jsonrpc = "2.0", id, error = new { code, message } };
        }

        static object Handle(Map request, HashSet<string> allowed)
        {
            string method = Get(request, "method") as string;
            object id = Get(request, "id");
            if ((Get(request, "jsonrpc") as string) != "2.0" || method == null)
                return Error(null, -32600, "Pedido inválido.");
            if (!request.ContainsKey("id")) return null;
            if (!(id is int || id is long || id is string)) return Error(null, -32600, "ID inválido.");
            var args = Get(request, "params") as Map;
            object result;
            if (method == "ping") result = new {};
            else if (method == "initialize")
            {
                string version = Get(args, "protocolVersion") as string;
                result = new {
                    protocolVersion = Array.IndexOf(Versions, version) < 0 ? Versions[0] : version,
                    capabilities = new { tools = new { listChanged = false } },
                    serverInfo = new { name = "OmniCommanderAI", version = "0.1.0" }
                };
            }
            else if (method == "tools/list")
            {
                var tools = new List<object> { new { name = "omni_status",
                    description = "Verifica a disponibilidade da ponte MCP local.",
                    inputSchema = new { type = "object", properties = new {}, additionalProperties = false },
                    annotations = new { readOnlyHint = true, openWorldHint = false } } };
                if (allowed.Count != 0)
                {
                    var reply = Exchange("tools/list", new Map());
                    foreach (var item in (object[])Get(Get(reply, "result") as Map, "tools"))
                        if ((Get(item as Map, "name") as string)!="omni_status" && allowed.Contains(Get(item as Map, "name") as string)) tools.Add(item);
                }
                result = new { tools };
            }
            else if (method == "tools/call")
            {
                string name = Get(args, "name") as string;
                if (name == "omni_status")
                    result = new { content = new[] { new { type = "text", text = "OmniCommander AI 0.1.0 · MCP local ativo." } } };
                else if (name != null && allowed.Contains(name))
                {
                    // Forward only the checked name and arguments, never client metadata or HTTP headers.
                    object payload = Get(args, "arguments") ?? new Map();
                    if (!(payload is Map)) return Error(id, -32602, "Argumentos inválidos.");
                    var reply = Exchange(method, new Map { {"name", name}, {"arguments", payload} });
                    reply["id"] = id;
                    return reply;
                }
                else return Error(id, -32602, "Ferramenta indisponível.");
            }
            else return Error(id, -32601, "Método desconhecido.");
            return new { jsonrpc = "2.0", id, result };
        }

        static void Respond(HttpListenerContext context, string expected, HashSet<string> allowed)
        {
            var req = context.Request;
            var res = context.Response;
            res.KeepAlive = false;
            res.Headers["Cache-Control"] = "no-store";
            var origin = req.Headers["Origin"];
            if (!IPAddress.IsLoopback(req.RemoteEndPoint.Address) || req.Headers["Host"] != Host ||
                (origin != null && origin != Origin)) { res.StatusCode = 403; return; }
            if (req.RawUrl != "/mcp" && req.RawUrl != "/mcp/") { res.StatusCode = 404; return; }
            if (!Match(req.Headers["Authorization"], expected)) {
                res.StatusCode = 401; res.AddHeader("WWW-Authenticate", "Bearer"); return;
            }
            if (req.HttpMethod != "POST") { res.StatusCode = 405; res.AddHeader("Allow", "POST"); return; }
            string version = req.Headers["MCP-Protocol-Version"];
            if (version != null && Array.IndexOf(Versions, version) < 0) { res.StatusCode = 400; return; }
            if (!String.Equals((req.ContentType ?? "").Split(';')[0].Trim(), "application/json",
                StringComparison.OrdinalIgnoreCase)) { res.StatusCode = 415; return; }
            if (req.ContentLength64 > Limit) { res.StatusCode = 413; return; }
            Map message;
            using (var body = new MemoryStream())
            {
                byte[] buffer = new byte[8192];
                int n;
                while ((n = req.InputStream.Read(buffer, 0, buffer.Length)) != 0) {
                    if (body.Length + n > Limit) { res.StatusCode = 413; return; }
                    body.Write(buffer, 0, n);
                }
                try { message = Json.DeserializeObject(Utf8.GetString(body.ToArray())) as Map; }
                catch (Exception) { res.StatusCode = 400; return; }
            }
            if (message == null) { res.StatusCode = 400; return; }
            object response;
            try { response = Handle(message, allowed); }
            catch (Exception) { response = Error(Get(message, "id"), -32002, "Operação interrompida. Confirma o resultado antes de repetir."); }
            if (response == null) { res.StatusCode = 202; return; }
            var json = Utf8.GetBytes(Json.Serialize(response));
            res.ContentType = "application/json; charset=utf-8";
            res.ContentLength64 = json.Length;
            res.OutputStream.Write(json, 0, json.Length);
        }

        public static int Run()
        {
            string token = Environment.GetEnvironmentVariable("OMNI_MCP_TOKEN") ?? "";
            if (!Regex.IsMatch(token, @"\A[0-9A-Fa-f]{64}\z")) return 2;
            Environment.SetEnvironmentVariable("OMNI_MCP_TOKEN", null);
            var allowed = new HashSet<string>(StringComparer.Ordinal);
            foreach (string item in (Environment.GetEnvironmentVariable("OMNI_HTTP_TOOLS") ?? "").Split(',')) {
                string name = item.Trim();
                if (name.Length == 0 || name == "omni_status") continue;
                if (!Regex.IsMatch(name, @"\A[A-Za-z0-9_.-]{1,128}\z")) return 2;
                allowed.Add(name);
            }
            using (var listener = new HttpListener())
            {
                listener.Prefixes.Add(Origin + "/");
                try { listener.Start(); } catch (HttpListenerException) { return 3; }
                while (true)
                {
                    var context = listener.GetContext();
                    try { Respond(context, "Bearer " + token, allowed); }
                    catch (Exception) { try { context.Response.StatusCode = 500; } catch (Exception) { } }
                    finally { try { context.Response.Close(); } catch (Exception) { } }
                }
            }
        }
    }
}
