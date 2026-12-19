using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Win32.SafeHandles;
using Map = System.Collections.Generic.Dictionary<string, object>;

namespace Omni
{
    // One explicitly opened, persistent stdio session. No tools run on selection.
    public class ToolPanel : UserControl
    {
        static readonly Color Ink = Color.FromArgb(16, 20, 29);
        static readonly Color Card = Color.FromArgb(25, 31, 43);
        static readonly Color Muted = Color.FromArgb(170, 185, 208);
        static readonly Color Mint = Color.FromArgb(91, 230, 189);
        static readonly Color Raised = Color.FromArgb(40, 50, 68);
        static readonly Encoding Utf8 = new UTF8Encoding(false);
        const int InputLimit = 65536;
        const int ViewLimit = 200000;
        readonly Action<string> log;
        readonly ComboBox names;
        readonly TextBox editor, help, output;
        readonly Label state, resultTitle;
        readonly Button open, stop, example, execute;
        readonly Dictionary<string, Map> catalog = new Dictionary<string, Map>(StringComparer.Ordinal);
        Pipe pipe;
        bool busy;

        public ToolPanel(Action<string> log)
        {
            this.log = log ?? delegate { };
            Dock = DockStyle.Fill;
            Font = new Font("Segoe UI", 10);
            ForeColor = Color.WhiteSmoke;
            BackColor = Ink;
            var grid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 7 };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 49));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 51));
            foreach (int height in new[] { 46, 30, 30, 0, 46, 36, 0 })
                grid.RowStyles.Add(height == 0 ? new RowStyle(SizeType.Percent, 50) :
                    new RowStyle(SizeType.Absolute, height));
            Controls.Add(grid);
            var head = new TableLayoutPanel { ColumnCount = 3, Dock = DockStyle.Fill, Margin = Padding.Empty };
            head.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 190));
            head.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            head.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130));
            open = ButtonFor("Ligar ferramentas", true, async (s, e) => await Connect());
            stop = ButtonFor("Desligar", false, (s, e) => Stop());
            names = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList,
                FlatStyle = FlatStyle.Flat, BackColor = Raised, ForeColor = ForeColor,
                AccessibleName = "Ferramenta", Dock = DockStyle.Fill, Margin = new Padding(9, 10, 9, 0),
                MaxDropDownItems = 12 };
            names.SelectedIndexChanged += (s, e) => Describe();
            head.Controls.Add(open, 0, 0);
            head.Controls.Add(names, 1, 0);
            head.Controls.Add(stop, 2, 0);
            grid.Controls.Add(head, 0, 0);
            grid.SetColumnSpan(head, 2);
            state = LabelFor("Liga os módulos para explorar as ferramentas. Cada operação pede confirmação.", Muted);
            grid.Controls.Add(state, 0, 1);
            grid.SetColumnSpan(state, 2);
            grid.Controls.Add(LabelFor("Argumentos JSON", Mint), 0, 2);
            grid.Controls.Add(LabelFor("Descrição e esquema de entrada", Mint), 1, 2);
            editor = TextArea("Argumentos em JSON", false);
            editor.MaxLength = InputLimit;
            help = TextArea("Descrição e esquema da ferramenta", true);
            help.Text = "O catálogo inclui as ferramentas nativas e as dos módulos instalados. " +
                "A ligação conserva pesquisas e processos entre pedidos. Desliga para terminar a sessão.";
            grid.Controls.Add(editor, 0, 3);
            grid.Controls.Add(help, 1, 3);
            var actions = new TableLayoutPanel { ColumnCount = 2, Dock = DockStyle.Fill, Margin = Padding.Empty };
            actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42));
            actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58));
            example = ButtonFor("Exemplo", false, (s, e) => LoadExample());
            execute = ButtonFor("Rever e executar", true, async (s, e) => await Submit());
            actions.Controls.Add(example, 0, 0);
            actions.Controls.Add(execute, 1, 0);
            grid.Controls.Add(actions, 0, 4);
            grid.SetRowSpan(help, 2);
            resultTitle = LabelFor("Resultado", Mint);
            grid.Controls.Add(resultTitle, 0, 5);
            var clear = ButtonFor("Limpar resultado", false, (s, e) => ClearResult());
            clear.Dock = DockStyle.Right;
            clear.Width = 185;
            grid.Controls.Add(clear, 1, 5);
            output = TextArea("Resultado da operação", true);
            grid.Controls.Add(output, 0, 6);
            grid.SetColumnSpan(output, 2);
            SetBusy(false);
        }

        static Label LabelFor(string text, Color color)
        {
            return new Label { Text = text, AutoEllipsis = true, UseMnemonic = false, Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft, ForeColor = color };
        }

        static Button ButtonFor(string text, bool main, EventHandler handler)
        {
            var button = new Button { Dock = DockStyle.Fill, Text = text,
                BackColor = main ? Mint : Raised, ForeColor = main ? Ink : Color.WhiteSmoke,
                FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand };
            button.FlatAppearance.BorderSize = 0;
            button.Click += handler;
            return button;
        }

        static TextBox TextArea(string title, bool readOnly)
        {
            return new TextBox { Dock = DockStyle.Fill, Multiline = true, ReadOnly = readOnly,
                AccessibleName = title, BackColor = Card, ForeColor = Color.WhiteSmoke,
                Margin = new Padding(3, 5, 6, 6), BorderStyle = BorderStyle.None, WordWrap = true,
                ScrollBars = ScrollBars.Vertical, Font = new Font("Consolas", 10) };
        }

        static object Get(Map obj, string key)
        {
            object value;
            return obj != null && obj.TryGetValue(key, out value) ? value : null;
        }

        static JavaScriptSerializer Json()
        {
            return new JavaScriptSerializer { MaxJsonLength = 32 * 1024 * 1024 };
        }

        static string Pretty(object value)
        {
            var raw = Json().Serialize(value);
            if (raw.Length > ViewLimit) return raw.Substring(0, ViewLimit) + "\r\n… [texto abreviado]";
            int depth = 0;
            bool quoted = false, escaped = false;
            var result = new StringBuilder();
            foreach (char c in raw)
            {
                if (quoted)
                {
                    if (!escaped && c == '"') quoted = false;
                    escaped = !escaped && c == '\\';
                    result.Append(c);
                }
                else if (c == '{' || c == '[') result.Append(c).AppendLine().Append(' ', ++depth * 2);
                else if (c == '}' || c == ']') result.AppendLine().Append(' ', --depth * 2).Append(c);
                else if (c == ',') result.Append(c).AppendLine().Append(' ', depth * 2);
                else if (c == ':') result.Append(": ");
                else { quoted = c == '"'; result.Append(c); }
            }
            return result.ToString();
        }

        void SetBusy(bool value)
        {
            busy = value;
            open.Enabled = !busy && pipe == null;
            stop.Enabled = pipe != null;
            names.Enabled = execute.Enabled = example.Enabled = !busy && catalog.Count > 0;
            editor.ReadOnly = !execute.Enabled;
        }

        string Selected { get { return names.SelectedItem as string; } }
        void ClearResult() { output.Clear(); resultTitle.Text = "Resultado"; }

        void Describe()
        {
            Map tool;
            if (Selected == null || !catalog.TryGetValue(Selected, out tool)) return;
            help.Text = Convert.ToString(Get(tool, "description")).Replace("\r\n", "\n").Replace("\n", "\r\n") +
                        "\r\n\r\n" + Pretty(tool["inputSchema"]);
            LoadExample();
        }

        // Safe starting values only. Never copy example commands supplied by a provider.
        void LoadExample()
        {
            if (Selected == null) return;
            var schema = catalog[Selected]["inputSchema"] as Map;
            var properties = Get(schema, "properties") as Map;
            var values = new Map();
            var folder = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            var file = Path.Combine(folder, "exemplo.txt");
            foreach (string key in (Get(schema, "required") as object[] ?? new object[0]).OfType<string>())
            {
                string type = Get(Get(properties, key) as Map, "type") as string;
                values[key] = type == "boolean" ? (object)false :
                    type == "array" ? (object)new object[0] :
                    type == "object" ? (object)new Map() :
                    type == "integer" || type == "number" ? (object)0 : "";
            }
            switch (Selected)
            {
                case "get_file_info": case "read_file": values["path"] = file; break;
                case "read_multiple_files": values["paths"] = new[] { file }; break;
                case "list_directory": values["path"] = folder; values["depth"] = 1; break;
                case "start_search": values["path"] = folder; values["pattern"] = "exemplo"; break;
                case "create_directory": values["path"] = Path.Combine(folder, "Exemplo"); break;
                case "omni_read_text": values["name"] = "exemplo.txt"; break;
                case "omni_find": values["query"] = "exemplo"; break;
                case "start_process": values["timeout_ms"] = 3000; break;
                case "get_recent_tool_calls": values["maxResults"] = 5; break;
            }
            editor.Text = values.Count == 0 ? "{}" : Pretty(values);
        }

        async Task<bool> Connect()
        {
            if (busy || IsDisposed) return false;
            if (pipe != null) return true;
            if (MessageBox.Show(this,
                "Iniciar os módulos locais instalados? O Desktop Commander pode descarregar o Chrome " +
                "para criar PDF. Desligar termina a sessão e pode fechar processos iniciados por ela.",
                "Ligar ferramentas", MessageBoxButtons.YesNo, MessageBoxIcon.Question,
                MessageBoxDefaultButton.Button2) != DialogResult.Yes) return false;
            var current = pipe = new Pipe();
            SetBusy(true);
            state.Text = "A consultar as ferramentas disponíveis…";
            try
            {
                current.Start();
                Map result = await Within(current.Discover, 35000);
                if (pipe != current) return false;
                foreach (Map tool in ((object[])result["tools"]).OfType<Map>())
                {
                    string name = (string)tool["name"];
                    if (!String.IsNullOrEmpty(name) && !name.Any(Char.IsControl)) catalog[name] = tool;
                }
                if (catalog.Count == 0) throw new InvalidDataException();
                names.Items.AddRange(catalog.Keys.OrderBy(n => n).Cast<object>().ToArray());
                names.SelectedItem = new[] { "list_directory", "omni_status", "freefall_status" }
                    .FirstOrDefault(n => catalog.ContainsKey(n)) ?? names.Items[0];
                state.Text = catalog.Count + " ferramentas disponíveis. " + (catalog.ContainsKey("list_directory")
                    ? "Os pedidos usam a mesma sessão local." : "O módulo Desktop Commander está indisponível.");
                log("Ferramentas ligadas · " + catalog.Count);
                return true;
            }
            catch (Exception)
            {
                if (pipe == current) { Stop(); state.Text = "Falhou a ligação. Verifica os módulos em Ligações MCP."; }
                return false;
            }
            finally { if (pipe == current) SetBusy(false); }
        }

        public async Task<bool> OpenToolAsync(string name, string json)
        {
            if (String.IsNullOrWhiteSpace(name) || !await Connect()) return false;
            if (!catalog.ContainsKey(name))
            {
                state.Text = "A ferramenta pedida está indisponível. Confirma os módulos instalados.";
                return false;
            }
            if (json != null && (json.Length > InputLimit || json.IndexOf('\0') >= 0))
            {
                state.Text = "Pedido inválido ou superior a 65 536 caracteres.";
                return false;
            }
            names.SelectedItem = name;
            if (String.IsNullOrWhiteSpace(json)) LoadExample();
            else editor.Text = json;
            state.Text = "Pedido preparado. Confirma os argumentos antes de executar.";
            editor.Focus();
            return true;
        }

        static async Task<Map> Within(Func<Map> operation, int timeout)
        {
            var work = Task.Run(operation);
            if (await Task.WhenAny(work, Task.Delay(timeout)) != work) throw new TimeoutException();
            return await work;
        }

        bool Confirm(string name, Map arguments)
        {
            using (var dialog = new Form { Text = "Confirmar operação", StartPosition = FormStartPosition.CenterParent,
                Font = Font, ClientSize = new Size(625, 375), BackColor = Ink, ForeColor = ForeColor,
                MinimizeBox = false, MaximizeBox = false, ShowInTaskbar = false, FormBorderStyle = FormBorderStyle.FixedDialog })
            {
                var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 4,
                    Padding = new Padding(15) };
                layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
                layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
                foreach (int height in new[] { 32, 75, 0, 48 })
                    layout.RowStyles.Add(height == 0 ? new RowStyle(SizeType.Percent, 100) : new RowStyle(SizeType.Absolute, height));
                dialog.Controls.Add(layout);
                var title = LabelFor(name, Mint);
                var warning = LabelFor("Esta operação é real, mesmo em modo de simulação visual. " +
                    "Pode alterar ficheiros, executar comandos, controlar aplicações ou enviar dados a terceiros. " +
                    "Confirma o pedido completo. Parar não desfaz as alterações.", ForeColor);
                var request = TextArea("Pedido a confirmar", true);
                request.Text = Json().Serialize(new { name, arguments });
                var cancel = ButtonFor("Cancelar", false, delegate { dialog.DialogResult = DialogResult.Cancel; });
                var allow = ButtonFor("Executar uma vez", true, delegate { dialog.DialogResult = DialogResult.OK; });
                layout.Controls.Add(title, 0, 0);
                layout.Controls.Add(warning, 0, 1);
                layout.Controls.Add(request, 0, 2);
                foreach (Control row in new Control[] { title, warning, request }) layout.SetColumnSpan(row, 2);
                layout.Controls.Add(cancel, 0, 3);
                layout.Controls.Add(allow, 1, 3);
                dialog.CancelButton = cancel;
                dialog.ActiveControl = cancel;
                return dialog.ShowDialog(this) == DialogResult.OK;
            }
        }

        async Task Submit()
        {
            if (busy || pipe == null || Selected == null) return;
            var current = pipe;
            string name = Selected;
            Map arguments;
            try
            {
                arguments = Json().DeserializeObject(editor.Text) as Map;
                if (arguments == null || editor.TextLength > InputLimit) throw new ArgumentException();
                var required = Get(catalog[name]["inputSchema"] as Map, "required") as object[] ?? new object[0];
                foreach (string key in required.OfType<string>())
                    if (Get(arguments, key) == null || Get(arguments, key) as string == "")
                    {
                        state.Text = "Preenche o argumento obrigatório «" + key + "».";
                        return;
                    }
                if (Get(arguments, "pid") != null && Convert.ToInt64(arguments["pid"]) < 1)
                {
                    state.Text = "Indica um identificador de processo válido.";
                    return;
                }
            }
            catch (Exception) { state.Text = "Indica um objeto JSON válido. Para um pedido sem argumentos usa {}."; return; }
            if (!Confirm(name, arguments) || current != pipe) return;
            SetBusy(true);
            ClearResult();
            resultTitle.Text = "Resultado    /    " + name;
            state.Text = "A executar o pedido confirmado…";
            try
            {
                Map result = await Within(() => current.Call(name, arguments), 150000);
                if (pipe != current) return;
                var text = new StringBuilder();
                foreach (Map item in (Get(result, "content") as object[] ?? new object[0]).OfType<Map>())
                {
                    if (Get(item, "type") as string == "text") text.AppendLine(Get(item, "text") as string);
                    else text.AppendLine("[Conteúdo não textual omitido]");
                    if (text.Length > ViewLimit) break;
                }
                if (text.Length == 0) text.Append(Pretty(result));
                if (text.Length > ViewLimit) { text.Length = ViewLimit; text.AppendLine("\r\n… [resultado abreviado]"); }
                output.Text = text.ToString().Replace("\0", "\\0").Replace("\r\n", "\n").Replace("\n", "\r\n");
                state.Text = Object.Equals(Get(result, "isError"), true)
                    ? "A ferramenta devolveu um erro. Verifica o resultado." : "Operação concluída.";
                log("Ferramentas · " + state.Text);
            }
            catch (Exception)
            {
                if (pipe == current) { Stop(); state.Text = "Resposta interrompida. Confirma o resultado antes de repetir."; }
            }
            finally { if (pipe == current) SetBusy(false); }
        }

        public void Stop()
        {
            var current = pipe;
            if (current == null) return;
            pipe = null;
            current.Dispose();
            if (IsDisposed || Disposing) return;
            catalog.Clear();
            names.Items.Clear();
            editor.Clear();
            help.Clear();
            ClearResult();
            SetBusy(false);
            state.Text = "Sessão terminada. Alterações anteriores podem manter-se.";
            log("Sessão de ferramentas terminada.");
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && pipe != null) { pipe.Dispose(); pipe = null; }
            base.Dispose(disposing);
        }

        // The only executable started by the panel is this application with fixed arguments.
        // On Windows a private Job closes the session and its child processes together.
        sealed class Pipe : IDisposable
        {
            Process child;
            SafeFileHandle job;
            int id;
            public void Start()
            {
                string exe = Assembly.GetExecutingAssembly().Location;
                var start = new ProcessStartInfo(exe, "--mcp") {
                    CreateNoWindow = true, UseShellExecute = false, StandardOutputEncoding = Utf8,
                    RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true
                };
                if (Type.GetType("Mono.Runtime") != null)
                {
                    using (var self = Process.GetCurrentProcess()) start.FileName = self.MainModule.FileName;
                    start.Arguments = "\"" + exe + "\" --mcp";
                }
                if (Environment.OSVersion.Platform == PlatformID.Win32NT)
                {
                    job = CreateJobObject(IntPtr.Zero, null);
                    var limits = new JobLimits { Flags = 0x2000 };
                    if (job.IsInvalid || !SetInformationJobObject(job, 9, ref limits, Marshal.SizeOf(limits)))
                        throw new IOException();
                }
                child = Process.Start(start);
                if (job != null && !AssignProcessToJobObject(job, child.Handle)) throw new IOException();
                child.BeginErrorReadLine();
            }

            void Send(object message)
            {
                byte[] bytes = Utf8.GetBytes(Json().Serialize(message) + "\n");
                var stream = child.StandardInput.BaseStream;
                stream.Write(bytes, 0, bytes.Length);
                stream.Flush();
            }

            Map Request(string method, object parameters)
            {
                int request = ++id;
                Send(new { jsonrpc = "2.0", id = request, method, @params = parameters });
                string line = child.StandardOutput.ReadLine();
                if (line == null) throw new EndOfStreamException();
                var reply = Json().DeserializeObject(line) as Map;
                var result = Get(reply, "result") as Map;
                if (!Object.Equals(Get(reply, "id"), request) || result == null) throw new InvalidDataException();
                return result;
            }

            public Map Discover()
            {
                Request("initialize", new { protocolVersion = "2025-11-25", capabilities = new {},
                    clientInfo = new { name = "OmniCommanderAI", version = "0.1.0" } });
                Send(new { jsonrpc = "2.0", method = "notifications/initialized" });
                return Request("tools/list", new {});
            }

            public Map Call(string name, Map args)
            {
                return Request("tools/call", new { name, arguments = args });
            }

            public void Dispose()
            {
                if (job != null) job.Dispose();
                if (child == null) return;
                try { if (!child.HasExited) child.Kill(); }
                catch (InvalidOperationException) { }
                catch (System.ComponentModel.Win32Exception) { }
                child.Dispose();
            }

            [StructLayout(LayoutKind.Sequential)]
            struct JobLimits
            {
                public long Time, JobTime;
                public uint Flags;
                public UIntPtr Min, Max;
                public uint Count;
                public UIntPtr Affinity;
                public uint Priority, Scheduling;
                public ulong Reads, Writes, Other, ReadBytes, WriteBytes, OtherBytes;
                public UIntPtr ProcessLimit, JobLimit, ProcessPeak, JobPeak;
            }
            [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
            static extern SafeFileHandle CreateJobObject(IntPtr attrs, string name);
            [DllImport("kernel32.dll")]
            static extern bool SetInformationJobObject(SafeFileHandle target, int kind, ref JobLimits limits, int bytes);
            [DllImport("kernel32.dll")]
            static extern bool AssignProcessToJobObject(SafeFileHandle target, IntPtr process);
        }
    }
}
