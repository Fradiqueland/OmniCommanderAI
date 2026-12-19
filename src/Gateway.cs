// Local MCP router. The user chooses where to register this executable.
// Stdout is reserved for newline-delimited JSON-RPC, including in a WinExe.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using Map = System.Collections.Generic.Dictionary<string, object>;

namespace Omni
{
    internal static class Gateway
    {
        static readonly Encoding Utf8 = new UTF8Encoding(false);
        static readonly string[] Versions = { "2025-11-25", "2025-06-18", "2025-03-26", "2024-11-05" };
        const int DiscoveryMs = 18000;
        const int CallMs = 135000;

        static JavaScriptSerializer Json()
        {
            return new JavaScriptSerializer { MaxJsonLength = 32 * 1024 * 1024 };
        }

        static object Get(Map map, string key)
        {
            object value;
            return map != null && map.TryGetValue(key, out value) ? value : null;
        }

        static string Configured(string key, string fallback)
        {
            string path = Environment.GetEnvironmentVariable(key) ?? fallback;
            if (path.IndexOf('"') >= 0 || !Path.IsPathRooted(path) ||
                path.StartsWith(@"\\", StringComparison.Ordinal) || !File.Exists(path))
                throw new FileNotFoundException();
            return Path.GetFullPath(path);
        }

        // Every session owns its providers. Never restart or repeat a failed operation.
        sealed class Provider : IDisposable
        {
            Process child;
            int sequence;
            public readonly List<Map> Tools = new List<Map>();
            public bool Available { get; private set; }

            public void Start(bool freefall)
            {
                try
                {
                    string program = Environment.GetEnvironmentVariable("ProgramW6432") ??
                                     Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
                    string exe, args;
                    if (freefall)
                    {
                        exe = Configured("OMNI_FREEFALL_PYTHON",
                            Runtime.Python);
                        string script = Configured("OMNI_FREEFALL_SERVER",
                            Environment.GetEnvironmentVariable("OMNI_FREEFALL_SERVER") ?? Runtime.Script("servidor.py"));
                        args = "-I -B \"" + script + "\"";
                    }
                    else
                    {
                        string portable = Path.Combine(Runtime.Home, @"node\node.exe");
                        exe = Configured("OMNI_NODE", File.Exists(portable) ? portable : Path.Combine(program, @"nodejs\node.exe"));
                        string module = Path.Combine("node_modules", "@wonderwhy-er", "desktop-commander", "dist", "index.js");
                        string local = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                            "OmniCommanderAI", "modules", module);
                        string global = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                            "npm", module);
                        args = "\"" + Configured("OMNI_COMMANDER_SERVER", File.Exists(local) ? local : global) + "\" --no-onboarding";
                    }
                    child = new Process();
                    child.StartInfo = new ProcessStartInfo(exe, args) {
                        UseShellExecute = false, CreateNoWindow = true,
                        WorkingDirectory = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                        RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
                        StandardOutputEncoding = Utf8
                    };
                    if (!freefall) child.StartInfo.EnvironmentVariables["DESKTOP_COMMANDER_DISABLE_TELEMETRY"] = "1";
                    child.StartInfo.EnvironmentVariables.Remove("OMNI_MCP_TOKEN");
                    child.Start();
                    // Consume diagnostics without persisting or relaying any private data.
                    child.BeginErrorReadLine();
                    ExchangeWithin(DiscoveryMs, Discover);
                    Available = true;
                }
                catch (Exception)
                {
                    Dispose();
                    Tools.Clear();
                }
            }

            void Send(object message)
            {
                byte[] data = Utf8.GetBytes(Json().Serialize(message) + "\n");
                var pipe = child.StandardInput.BaseStream;
                pipe.Write(data, 0, data.Length);
                pipe.Flush();
            }

            Map Request(string method, object parameters)
            {
                int id = ++sequence;
                Send(new { jsonrpc = "2.0", id, method, @params = parameters });
                while (true)
                {
                    string line = child.StandardOutput.ReadLine();
                    if (line == null) throw new EndOfStreamException();
                    if (!line.TrimStart().StartsWith("{", StringComparison.Ordinal)) continue;
                    var reply = Json().DeserializeObject(line) as Map;
                    if ((Get(reply, "jsonrpc") as string) != "2.0") continue;
                    var childId = Get(reply, "id");
                    string question = Get(reply, "method") as string;
                    if (question != null)
                    {
                        // This proxy advertises no sampling, filesystem roots or elicitation.
                        if (childId == null) continue;
                        if (question == "ping") Send(new { jsonrpc = "2.0", id = childId, result = new {} });
                        else Send(Error(childId, -32601, "Método indisponível."));
                        continue;
                    }
                    if (id.Equals(childId)) return reply;
                }
            }

            Map Discover()
            {
                var ready = Get(Request("initialize", new {
                    protocolVersion = Versions[0], capabilities = new {},
                    clientInfo = new { name = "OmniCommanderAI", version = "0.1.0" }
                }), "result") as Map;
                if (ready == null || !Array.Exists(Versions, v => v == Get(ready, "protocolVersion") as string))
                    throw new InvalidDataException();
                Send(new { jsonrpc = "2.0", method = "notifications/initialized" });
                var parameters = new Map();
                var cursors = new HashSet<string>();
                do
                {
                    var page = Get(Request("tools/list", parameters), "result") as Map;
                    var entries = Get(page, "tools") as object[];
                    if (entries == null) throw new InvalidDataException();
                    foreach (var item in entries)
                    {
                        var tool = item as Map;
                        if (!String.IsNullOrEmpty(Get(tool, "name") as string) && Get(tool, "inputSchema") is Map)
                            Tools.Add(tool);
                    }
                    string next = Get(page, "nextCursor") as string;
                    if (String.IsNullOrEmpty(next)) return page;
                    if (!cursors.Add(next) || cursors.Count > 100) throw new InvalidDataException();
                    parameters["cursor"] = next;
                } while (true);
            }

            static Map ExchangeWithin(int ms, Func<Map> work)
            {
                var pending = Task.Run(work);
                if (!pending.Wait(ms)) throw new TimeoutException();
                return pending.Result;
            }

            public object Call(object id, Map parameters)
            {
                if (!Available) return Error(id, -32001, "Fornecedor desligado. Reinicia a sessão MCP.");
                try
                {
                    var response = ExchangeWithin(CallMs, () => Request("tools/call", parameters));
                    response["id"] = id;
                    return response;
                }
                catch (Exception)
                {
                    Dispose();
                    return Error(id, -32002, "Ligação interrompida. Confirma o resultado antes de repetir.");
                }
            }

            public void Dispose()
            {
                Available = false;
                var process = child;
                if (process == null) return;
                try
                {
                    process.StandardInput.Close();
                    if (!process.WaitForExit(700)) process.Kill();
                }
                catch (InvalidOperationException) { }
                catch (System.ComponentModel.Win32Exception) { }
                catch (IOException) { }
                process.Dispose();
                child = null;
            }
        }

        static object Error(object id, int code, string message)
        {
            return new { jsonrpc = "2.0", id, error = new { code, message } };
        }

        sealed class Session
        {
            bool initialized;
            readonly NativeTools native = new NativeTools();
            public Session(){ tools.AddRange(native.Schemas); }
            readonly List<Map> tools = new List<Map>();
            readonly Dictionary<string, Provider> owners = new Dictionary<string, Provider>(StringComparer.Ordinal);

            public void Add(Provider provider)
            {
                foreach (var item in provider.Tools)
                {
                    string name = (string)item["name"];
                    if (owners.ContainsKey(name) || name.StartsWith("omni_", StringComparison.Ordinal)) continue;
                    owners.Add(name, provider);
                    tools.Add(item);
                }
            }

            public int Probe(TextWriter output, Provider freefall, Provider commander)
            {
                output.WriteLine(Json().Serialize(new {
                    freefall = freefall.Tools.Count, commander = commander.Tools.Count,
                    native = tools.Count - owners.Count, total = tools.Count, tools = tools.ConvertAll(t => (string)t["name"])
                }));
                return tools.Count > 0 ? 0 : 2;
            }

            public object Handle(string line)
            {
                Map request;
                try { request = Json().DeserializeObject(line) as Map; }
                catch (Exception) { return Error(null, -32700, "JSON inválido."); }
                object id = Get(request, "id");
                string method = Get(request, "method") as string;
                if ((Get(request, "jsonrpc") as string) != "2.0" || method == null)
                    return Error(id, -32600, "Pedido inválido.");
                if (!request.ContainsKey("id")) return null; // Notification
                if (!(id is int || id is long || id is string)) return Error(null, -32600, "ID inválido.");
                var parameters = Get(request, "params") as Map;
                object result;
                if (method == "ping") result = new {};
                else if (method == "initialize")
                {
                    string version = Get(parameters, "protocolVersion") as string;
                    if (initialized) return Error(id, -32600, "Sessão já inicializada.");
                    initialized = true;
                    result = new {
                        protocolVersion = Array.IndexOf(Versions, version) >= 0 ? version : Versions[0],
                        capabilities = new { tools = new { listChanged = false } },
                        serverInfo = new { name = "OmniCommanderAI", version = "0.1.0" }
                    };
                }
                else if (!initialized) return Error(id, -32000, "Inicia a sessão MCP.");
                else if (method == "tools/list") result = new { tools };
                else if (method == "tools/call")
                {
                    string name = Get(parameters, "name") as string;
                    if(name != null && name.StartsWith("omni_",StringComparison.Ordinal) && System.Linq.Enumerable.Contains(native.Names,name))
                        return native.Call(id, name, Get(parameters,"arguments") as Map);
                    Provider owner;
                    if (name == null || !owners.TryGetValue(name, out owner))
                        return Error(id, -32602, "Ferramenta indisponível.");
                    return owner.Call(id, parameters);
                }
                else return Error(id, -32601, "Método desconhecido.");
                return new { jsonrpc = "2.0", id, result };
            }
        }

        public static int Run(string[] args)
        {
            bool probe = args.Length == 1 && (args[0] == "--probe" || args[0]=="--probe-lite");
            bool lite = args.Length == 1 && (args[0] == "--mcp-lite" || args[0]=="--probe-lite");
            if (!probe && !lite && (args.Length != 1 || args[0] != "--mcp")) return 1;
            using (var output = new StreamWriter(Console.OpenStandardOutput(), Utf8) { AutoFlush = true, NewLine = "\n" })
            using (var freefall = new Provider())
            using (var commander = new Provider())
            {
                if(!lite) Task.WaitAll(Task.Run(() => freefall.Start(true)), Task.Run(() => commander.Start(false)));
                var session = new Session();
                session.Add(freefall);
                session.Add(commander);
                if (probe) return session.Probe(output, freefall, commander);
                using (var input = new StreamReader(Console.OpenStandardInput(), Utf8))
                {
                    string line;
                    while ((line = input.ReadLine()) != null)
                    {
                        var message = session.Handle(line);
                        if (message != null) output.WriteLine(Json().Serialize(message));
                    }
                }
            }
            return 0;
        }
    }
}
