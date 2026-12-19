using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Omni
{
    /// <summary>User-directed desktop tools. No shell, network service or background index.</summary>
    public sealed class WorkspacePanel : UserControl
    {
        static readonly Color Canvas = Color.FromArgb(16, 20, 29);
        static readonly Color Surface = Color.FromArgb(25, 31, 43);
        static readonly Color Raised = Color.FromArgb(39, 49, 65);
        static readonly Color Muted = Color.FromArgb(173, 186, 205);
        static readonly Color Mint = Color.FromArgb(91, 230, 189);
        static readonly UTF8Encoding Utf8 = new UTF8Encoding(false, true);
        const int MaxBytes = 1024 * 1024, MaxHits = 1000;
        readonly Action<string> log;
        readonly TextBox path = Field(), query = Field();
        readonly CheckBox content = new CheckBox { Text = "No texto", AutoSize = true, Anchor = AnchorStyles.Left };
        readonly Label info = new Label { ForeColor = Muted, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true };
        readonly ListView files = Grid("Nome", "Tipo", "Tamanho", "Pasta");
        readonly ListView procs = Grid("Aplicação", "PID", "Memória", "Janela");
        readonly Panel browser = new Panel { Dock = DockStyle.Fill }, processes = new Panel { Dock = DockStyle.Fill };
        readonly Button fileTab, processTab, cancel, open, copy, move, close, createText, createFolder;
        string folder;
        CancellationTokenSource pending;

        public WorkspacePanel(Action<string> log)
        {
            this.log = log ?? delegate { };
            Dock = DockStyle.Fill;
            BackColor = Canvas;
            ForeColor = Color.WhiteSmoke;
            Font = new Font("Segoe UI", 10);
            Padding = new Padding(12);
            path.AccessibleName = "Pasta atual";
            query.AccessibleName = "Texto a procurar";
            files.AccessibleName = "Pastas e ficheiros";
            procs.AccessibleName = "Processos da sessão atual";
            info.UseMnemonic = false;
            fileTab = Btn("Ficheiros", (s,e) => SelectPage(false));
            processTab = Btn("Processos", (s,e) => SelectPage(true));
            processes.Visible = false;
            Controls.Add(browser);
            Controls.Add(processes);
            Controls.Add(Bar(fileTab, processTab));
            info.Height = 30;
            info.Dock = DockStyle.Bottom;
            Controls.Add(info);

            open = Btn("Abrir", (s,e) => Open(), true);
            copy = Btn("Copiar…", (s,e) => Transfer(false));
            move = Btn("Mover…", (s,e) => Transfer(true));
            cancel = Btn("Parar", (s,e) => Stop());
            createText = Btn("Novo texto", (s,e) => Editor(null));
            createFolder = Btn("Nova pasta", (s,e) => NewFolder());
            var actions = Bar(open, createText, createFolder, copy, move);
            actions.Dock = DockStyle.Bottom;
            browser.Controls.Add(files);
            browser.Controls.Add(actions);
            browser.Controls.Add(Bar(query, content, Btn("Procurar", (s,e) => Search()), cancel));
            browser.Controls.Add(Bar(path, Btn("Ir", (s,e) => Browse(path.Text)), Btn("Subir", (s,e) => Up()), Btn("Escolher…", (s,e) => Choose())));
            path.KeyDown += (s,e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Browse(path.Text); } };
            query.KeyDown += (s,e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Search(); } };
            files.ItemActivate += (s,e) => Open();
            files.SelectedIndexChanged += (s,e) => EnableActions();

            close = Btn("Pedir saída", (s,e) => RequestExit());
            procs.SelectedIndexChanged += (s,e) => {
                var row = Selected(procs);
                close.Enabled = row != null && row.Tag != null;
            };
            processes.Controls.Add(procs);
            processes.Controls.Add(Bar(Btn("Iniciar aplicação…", (s,e) => Launch(), true), Btn("Atualizar", (s,e) => RefreshProcesses()), close));
            folder = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            if (string.IsNullOrEmpty(folder)) folder = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            // Defer all I/O until this page is actually opened.
            VisibleChanged += (s,e) => { if (Visible && !loaded) LoadFolder(); };
            Load += (s,e) => { if (Visible && !loaded) LoadFolder(); };
            TabStyle(false);
            EnableActions();
        }

        bool loaded;
        void LoadFolder() { loaded = true; Browse(folder); }

        public void OpenFolder(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return;
            if (InvokeRequired) { BeginInvoke(new Action<string>(OpenFolder), path); return; }
            loaded = true;
            TabStyle(false);
            processes.Visible = false;
            browser.Visible = true;
            Browse(path);
        }

        public void Stop()
        {
            var job = pending;
            if (job != null) try { job.Cancel(); } catch (ObjectDisposedException) { }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) Stop();
            base.Dispose(disposing);
        }

        static TextBox Field()
        {
            return new TextBox { BackColor = Raised, ForeColor = Color.WhiteSmoke, BorderStyle = BorderStyle.FixedSingle,
                Anchor = AnchorStyles.Left | AnchorStyles.Right, Margin = new Padding(0, 3, 10, 3) };
        }

        static Button Btn(string name, EventHandler click, bool primary = false)
        {
            var b = new Button { Text = name, FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand, AutoSize = true,
                Padding = new Padding(9, 2, 9, 2), Margin = new Padding(0, 2, 7, 5), Height = 34, Width = 60,
                BackColor = primary ? Mint : Raised, ForeColor = primary ? Canvas : Color.WhiteSmoke };
            b.FlatAppearance.BorderSize = 0;
            b.Click += click;
            return b;
        }

        static TableLayoutPanel Bar(params Control[] controls)
        {
            var row = new TableLayoutPanel { Dock = DockStyle.Top, Height = 43, ColumnCount = controls.Length + 1, RowCount = 1 };
            row.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            for (int i = 0; i < controls.Length; i++)
            {
                bool fill = controls[i] is TextBox || controls[i] is Label;
                row.ColumnStyles.Add(fill ? new ColumnStyle(SizeType.Percent, 100) : new ColumnStyle(SizeType.AutoSize));
                row.Controls.Add(controls[i], i, 0);
            }
            row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            return row;
        }

        static ListView Grid(params string[] labels)
        {
            var grid = new ListView { View = View.Details, BorderStyle = BorderStyle.None, Dock = DockStyle.Fill,
                FullRowSelect = true, MultiSelect = false, HideSelection = false, BackColor = Surface,
                ForeColor = Color.WhiteSmoke, HeaderStyle = ColumnHeaderStyle.Nonclickable, OwnerDraw = true,
                ShowItemToolTips = true, UseCompatibleStateImageBehavior = false };
            foreach (string label in labels) grid.Columns.Add(label);
            grid.Resize += (s,e) => {
                int w = Math.Max(450, grid.ClientSize.Width - SystemInformation.VerticalScrollBarWidth - 4);
                grid.Columns[0].Width = w * 35 / 100;
                grid.Columns[1].Width = 95;
                grid.Columns[2].Width = 115;
                grid.Columns[3].Width = w - grid.Columns[0].Width - 210;
            };
            grid.DrawColumnHeader += (s,e) => PaintCell(e.Graphics, e.Bounds, grid.Font, e.Header.Text, Raised, Muted);
            grid.DrawSubItem += (s,e) => PaintCell(e.Graphics, e.Bounds, grid.Font, e.SubItem.Text,
                e.Item.Selected ? Color.FromArgb(37, 76, 80) : Surface,
                e.ColumnIndex == 0 ? (e.Item.Tag is DirectoryInfo ? Mint : Color.WhiteSmoke) : Muted);
            return grid;
        }

        static void PaintCell(Graphics g, Rectangle r, Font font, string text, Color bg, Color fg)
        {
            using (var brush = new SolidBrush(bg)) g.FillRectangle(brush, r);
            r.Inflate(-7, 0);
            if (r.Width > 0) TextRenderer.DrawText(g, text, font, r, fg, TextFormatFlags.EndEllipsis |
                TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }

        void TabStyle(bool process)
        {
            processTab.BackColor = process ? Mint : Raised;
            processTab.ForeColor = process ? Canvas : Muted;
            fileTab.BackColor = process ? Raised : Mint;
            fileTab.ForeColor = process ? Muted : Canvas;
        }

        void SelectPage(bool process)
        {
            Stop();
            TabStyle(process);
            browser.Visible = !process;
            processes.Visible = process;
            if (process) RefreshProcesses();
            else Browse(folder);
        }

        void EnableActions()
        {
            var item = Selected(files);
            open.Enabled = item != null && pending == null;
            copy.Enabled = move.Enabled = open.Enabled && item.Tag is FileInfo;
            createText.Enabled = createFolder.Enabled = pending == null;
            cancel.Enabled = pending != null;
        }

        static ListViewItem Selected(ListView grid) { return grid.SelectedItems.Count == 1 ? grid.SelectedItems[0] : null; }

        void Error(Exception err)
        {
            info.Text = "Operação interrompida";
            MessageBox.Show(this, err.Message, "OmniCommander AI", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        bool Confirm(string message)
        {
            return MessageBox.Show(this, message, "Confirmar ação", MessageBoxButtons.YesNo,
                MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.Yes;
        }

        void Choose()
        {
            using (var pick = new FolderBrowserDialog { SelectedPath = folder, Description = "Escolhe a pasta de trabalho" })
                if (pick.ShowDialog(this) == DialogResult.OK) Browse(pick.SelectedPath);
        }

        void Up()
        {
            try { var parent = Directory.GetParent(folder); if (parent != null) Browse(parent.FullName); }
            catch (Exception ex) { Error(ex); }
        }

        void Search() { Browse(path.Text, query.Text.Trim(), content.Checked); }

        sealed class Result
        {
            public readonly List<FileSystemInfo> Items = new List<FileSystemInfo>();
            public int Skipped;
        }

        static bool Unreadable(Exception ex)
        {
            return ex is IOException || ex is UnauthorizedAccessException || ex is System.Security.SecurityException ||
                ex is DecoderFallbackException || ex is InvalidDataException;
        }

        static Result Find(string root, string term, bool inText, CancellationToken token)
        {
            var result = new Result();
            var dirs = new Stack<DirectoryInfo>();
            dirs.Push(new DirectoryInfo(root));
            while (dirs.Count > 0)
            {
                var dir = dirs.Pop();
                try
                {
                    foreach (var f in dir.EnumerateFileSystemInfos())
                    {
                        token.ThrowIfCancellationRequested();
                        if ((f.Attributes & FileAttributes.ReparsePoint) != 0) { result.Skipped++; continue; }
                        var child = f as DirectoryInfo;
                        var file = f as FileInfo;
                        if (term.Length > 0 && child != null) dirs.Push(child);
                        if (term.Length > 0 && inText)
                        {
                            if (file == null) continue;
                            try
                            {
                                if (file.Length > MaxBytes) { result.Skipped++; continue; }
                                if (Decode(Read(file.FullName)).IndexOf(term, StringComparison.OrdinalIgnoreCase) < 0) continue;
                            }
                            catch (Exception ex) { if (!Unreadable(ex)) throw; result.Skipped++; continue; }
                        }
                        else if (f.Name.IndexOf(term, StringComparison.OrdinalIgnoreCase) < 0) continue;
                        result.Items.Add(f);
                        if (result.Items.Count >= MaxHits) return result;
                    }
                }
                catch (Exception ex) { if (dir.FullName == root || !Unreadable(ex)) throw; result.Skipped++; }
            }
            return result;
        }

        async void Browse(string location, string term = "", bool inText = false)
        {
            Stop();
            var job = pending = new CancellationTokenSource();
            files.Items.Clear();
            EnableActions();
            info.Text = term.Length == 0 ? "A ler a pasta…" : "A procurar nas subpastas…";
            try
            {
                string root = Path.GetFullPath(location.Trim().Trim('"'));
                path.Text = root;
                var result = await Task.Run(() => Find(root, term, inText, job.Token), job.Token);
                job.Token.ThrowIfCancellationRequested();
                if (IsDisposed || pending != job) return;
                folder = path.Text = root;
                if (term.Length == 0) query.Clear();
                var rows = result.Items.OrderBy(f => f is FileInfo).ThenBy(f => f.Name).Select(f => {
                    var file = f as FileInfo;
                    return new ListViewItem(new[] { f.Name, file == null ? "Pasta" : file.Extension.TrimStart('.').ToUpperInvariant(),
                        file == null ? "" : SizeText(file.Length), Path.GetDirectoryName(f.FullName) })
                        { Tag = f, ToolTipText = f.FullName };
                }).ToArray();
                files.Items.AddRange(rows);
                info.Text = rows.Length + (rows.Length == 1 ? " elemento" : " elementos") +
                    (rows.Length == MaxHits ? "   ·   Limite atingido" : "") +
                    (result.Skipped == 0 ? "" : "   ·   " + result.Skipped + " ignorados") +
                    (term.Length == 0 ? "   ·   Pesquisa por nome ou em texto UTF-8 até 1 MiB" : "   ·   Pesquisa em subpastas");
            }
            catch (OperationCanceledException)
            {
                if (!IsDisposed && pending == job)
                {
                    path.Text = folder;
                    if (browser.Visible) info.Text = "Pesquisa interrompida";
                }
            }
            catch (Exception ex) { if (!IsDisposed && pending == job && !job.IsCancellationRequested) { path.Text = folder; Error(ex); } }
            finally
            {
                if (pending == job) { pending = null; if (!IsDisposed) EnableActions(); }
                job.Dispose();
            }
        }

        static string SizeText(long n)
        {
            return n >= MaxBytes ? (n / (double)MaxBytes).ToString("0.#") + " MiB" :
                n >= 1024 ? (n / 1024.0).ToString("0.#") + " KiB" : n + " B";
        }

        void Open()
        {
            var row = Selected(files);
            if (row == null || pending != null) return;
            if (row.Tag is DirectoryInfo) Browse(((DirectoryInfo)row.Tag).FullName);
            else Editor(((FileInfo)row.Tag).FullName);
        }

        void Transfer(bool moving)
        {
            var item = Selected(files);
            if (item == null || !(item.Tag is FileInfo)) return;
            var file = (FileInfo)item.Tag;
            using (var dialog = new SaveFileDialog { InitialDirectory = folder, FileName = file.Name,
                Title = moving ? "Mover ou mudar o nome" : "Copiar para", OverwritePrompt = false })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    if (moving)
                    {
                        if (!Confirm("Mover o ficheiro?\n\n" + file.FullName + "\n→ " + dialog.FileName)) return;
                        File.Move(file.FullName, dialog.FileName);
                    }
                    else File.Copy(file.FullName, dialog.FileName, false);
                    log(moving ? "Ficheiro movido" : "Ficheiro copiado");
                    Browse(folder);
                }
                catch (Exception ex) { Error(ex); }
            }
        }

        void NewFolder()
        {
            using (var dialog = new Form { Text = "Nova pasta", StartPosition = FormStartPosition.CenterParent,
                BackColor = Canvas, ForeColor = ForeColor, Font = Font, Padding = new Padding(12),
                FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false, ClientSize = new Size(460, 110) })
            {
                var name = Field();
                var create = Btn("Criar", (s,e) => {
                    string leaf = name.Text.Trim();
                    if (leaf.Length == 0 || leaf.EndsWith(".") || leaf.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                    {
                        MessageBox.Show(dialog, "Introduz um nome de pasta válido.");
                        return;
                    }
                    try
                    {
                        string dest = Path.Combine(folder, leaf);
                        if (Directory.Exists(dest)) throw new IOException("Já existe uma pasta com este nome.");
                        Directory.CreateDirectory(dest);
                        dialog.DialogResult = DialogResult.OK;
                    }
                    catch (Exception ex) { MessageBox.Show(dialog, ex.Message, "Não foi possível criar a pasta"); }
                }, true);
                dialog.Controls.Add(Bar(name, create));
                dialog.Controls.Add(new Label { Text = folder, AutoEllipsis = true, Dock = DockStyle.Top, Height = 32 });
                dialog.AcceptButton = create;
                if (dialog.ShowDialog(this) == DialogResult.OK) { log("Pasta criada"); Browse(folder); }
            }
        }

        static byte[] Read(string file)
        {
            using (var input = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                if (input.Length > MaxBytes) throw new InvalidDataException("O editor aceita ficheiros até 1 MiB.");
                using (var reader = new BinaryReader(input)) return reader.ReadBytes((int)input.Length);
            }
        }

        static bool Bom(byte[] bytes) { return bytes.Length >= 3 && bytes[0] == 239 && bytes[1] == 187 && bytes[2] == 191; }

        static string Decode(byte[] bytes)
        {
            if (Array.IndexOf(bytes, (byte)0) >= 0) throw new InvalidDataException("O editor só abre texto UTF-8.");
            int start = Bom(bytes) ? 3 : 0;
            return Utf8.GetString(bytes, start, bytes.Length - start);
        }

        static void Save(string file, byte[] original, byte[] bytes)
        {
            if (bytes.Length > MaxBytes) throw new InvalidDataException("O texto excede o limite de 1 MiB.");
            string temp = Path.Combine(Path.GetDirectoryName(file), Path.GetRandomFileName());
            bool created = false;
            try
            {
                using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    created = true;
                    stream.Write(bytes, 0, bytes.Length);
                    stream.Flush(true);
                }
                if (original == null) File.Move(temp, file);
                else
                {
                    if ((File.GetAttributes(file) & FileAttributes.ReparsePoint) != 0 || !Read(file).SequenceEqual(original))
                        throw new IOException("O ficheiro mudou no disco. Volta a abri-lo antes de guardar.");
                    File.Replace(temp, file, null);
                }
                created = false;
            }
            finally { if (created) File.Delete(temp); }
        }

        void Editor(string file)
        {
            try
            {
                byte[] original = file == null ? null : Read(file);
                string text = original == null ? "" : Decode(original);
                bool lf = text.Contains("\n") && !text.Contains("\r");
                using (var dialog = new Form { Text = file ?? "Novo texto", StartPosition = FormStartPosition.CenterParent,
                    BackColor = Canvas, ForeColor = ForeColor, Font = Font, Padding = new Padding(14),
                    MinimumSize = new Size(480, 300), ClientSize = new Size(740, 475), KeyPreview = true })
                {
                    var editor = new TextBox { Multiline = true, ScrollBars = ScrollBars.Both, WordWrap = false, AcceptsTab = true,
                        AcceptsReturn = true, MaxLength = MaxBytes, Font = new Font("Consolas", 11), Dock = DockStyle.Fill,
                        BackColor = Surface, ForeColor = ForeColor, BorderStyle = BorderStyle.None, Text = lf ? text.Replace("\n", "\r\n") : text };
                    bool dirty = false;
                    editor.TextChanged += (s,e) => dirty = true;
                    var save = Btn("Guardar", (s,e) => {
                        try
                        {
                            string target = file;
                            if (file == null)
                            {
                                using (var pick = new SaveFileDialog { InitialDirectory = folder, Filter = "Texto|*.txt|Todos os ficheiros|*.*", OverwritePrompt = false })
                                {
                                    if (pick.ShowDialog(dialog) != DialogResult.OK) return;
                                    target = pick.FileName;
                                }
                            }
                            else if (!Confirm("Guardar as alterações?\n\n" + target)) return;
                            byte[] bytes = Utf8.GetBytes(lf ? editor.Text.Replace("\r\n", "\n") : editor.Text);
                            if (original != null && Bom(original)) bytes = Encoding.UTF8.GetPreamble().Concat(bytes).ToArray();
                            Save(target, original, bytes);
                            dirty = false;
                            dialog.DialogResult = DialogResult.OK;
                        }
                        catch (Exception ex) { MessageBox.Show(dialog, ex.Message, "Não foi possível guardar"); }
                    }, true);
                    dialog.Controls.Add(editor);
                    var bar = Bar(save, Btn("Fechar", (s,e) => dialog.Close()), new Label { Text = "UTF-8    ·    Ctrl + S", ForeColor = Muted,
                        TextAlign = ContentAlignment.MiddleRight, Dock = DockStyle.Fill });
                    bar.Dock = DockStyle.Bottom;
                    dialog.Controls.Add(bar);
                    dialog.KeyDown += (s,e) => { if (e.Control && e.KeyCode == Keys.S) { e.SuppressKeyPress = true; save.PerformClick(); } };
                    dialog.FormClosing += (s,e) => {
                        if (dirty && MessageBox.Show(dialog, "Descartar as alterações?", "Fechar", MessageBoxButtons.YesNo,
                            MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) e.Cancel = true;
                    };
                    if (dialog.ShowDialog(this) == DialogResult.OK) { log("Texto guardado"); Browse(folder); }
                }
            }
            catch (Exception ex) { Error(ex); }
        }

        void RefreshProcesses()
        {
            procs.Items.Clear();
            close.Enabled = false;
            int session;
            using (var self = Process.GetCurrentProcess()) session = self.SessionId;
            var rows = new List<ListViewItem>();
            foreach (var p in Process.GetProcesses())
                using (p)
                {
                    try
                    {
                        if (p.SessionId != session) continue;
                        var row = new ListViewItem(new[] { p.ProcessName, p.Id.ToString(), SizeText(p.WorkingSet64), p.MainWindowTitle });
                        if (p.MainWindowHandle != IntPtr.Zero) row.Tag = Tuple.Create(p.Id, p.StartTime);
                        rows.Add(row);
                    }
                    catch (InvalidOperationException) { }
                    catch (System.ComponentModel.Win32Exception) { }
                }
            procs.Items.AddRange(rows.OrderBy(r => r.Text).ToArray());
            info.Text = rows.Count + " processos nesta sessão   ·   Só podes pedir a saída de aplicações com uma janela.";
        }

        void RequestExit()
        {
            var row = Selected(procs);
            var id = row == null ? null : row.Tag as Tuple<int, DateTime>;
            if (id == null) { info.Text = "Seleciona uma aplicação com uma janela aberta."; return; }
            if (Elevated()) return;
            using (var current = Process.GetCurrentProcess())
                if (id.Item1 == current.Id) { info.Text = "Usa o botão de fechar do OmniCommander AI."; return; }
            if (!Confirm("Pedir a saída de " + row.Text + " (PID " + id.Item1 + ")?\nGuarda o teu trabalho primeiro.")) return;
            try
            {
                using (var app = Process.GetProcessById(id.Item1))
                {
                    if (app.StartTime != id.Item2 || !app.CloseMainWindow()) throw new InvalidOperationException("Não foi possível pedir a saída.");
                    info.Text = "Pedido enviado. Atualiza a lista para confirmar a saída.";
                    log("Pedido de saída enviado");
                }
            }
            catch (Exception ex) { Error(ex); }
        }

        bool Elevated()
        {
            using (var identity = WindowsIdentity.GetCurrent())
            {
                if (!new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator)) return false;
            }
            info.Text = "Abre o OmniCommander AI sem privilégios de administrador para gerir processos.";
            return true;
        }

        void Launch()
        {
            if (Elevated()) return;
            using (var pick = new OpenFileDialog { Title = "Escolhe uma aplicação de confiança", Filter = "Aplicações|*.exe", CheckFileExists = true })
            {
                if (pick.ShowDialog(this) != DialogResult.OK || !string.Equals(Path.GetExtension(pick.FileName), ".exe", StringComparison.OrdinalIgnoreCase)) return;
                if (!Confirm("Iniciar esta aplicação com as tuas permissões?\n\n" + pick.FileName)) return;
                try
                {
                    using (Process.Start(new ProcessStartInfo(pick.FileName) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(pick.FileName) })) { }
                    log("Aplicação iniciada");
                    RefreshProcesses();
                }
                catch (Exception ex) { Error(ex); }
            }
        }
    }
}
