using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32.SafeHandles;

namespace Omni
{
    // Every submission gets a fresh, non-interactive Windows PowerShell process.
    // Only the local button and Ctrl+Enter in the editor can submit a command.
    public class ConsolePanel : UserControl
    {
        static readonly Color Ink = Color.FromArgb(16, 20, 29);
        static readonly Color Card = Color.FromArgb(25, 31, 43);
        static readonly Color Mint = Color.FromArgb(91, 230, 189);
        static readonly Color Muted = Color.FromArgb(179, 192, 211);
        const int Limit = 120000;
        readonly Action<string> log;
        readonly TextBox folder = new TextBox(), editor = new TextBox(), output = new TextBox();
        readonly Label status = new Label();
        readonly Button browse, run, cancel;
        readonly StringBuilder buffer = new StringBuilder();
        readonly System.Windows.Forms.Timer flush = new System.Windows.Forms.Timer { Interval = 90 };
        CancellationTokenSource active;
        bool clipped;

        public ConsolePanel(Action<string> log)
        {
            this.log = log ?? delegate { };
            Dock = DockStyle.Fill;
            BackColor = Ink;
            ForeColor = Color.WhiteSmoke;
            Font = new Font("Segoe UI", 10);
            var grid = new TableLayoutPanel {
                Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 6, Padding = new Padding(12)
            };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            foreach (int height in new[] { 28, 42, 0, 48, 0, 30 })
                grid.RowStyles.Add(height == 0 ? new RowStyle(SizeType.Percent,
                    grid.RowStyles.Count == 2 ? 32 : 68) : new RowStyle(SizeType.Absolute, height));
            Controls.Add(grid);
            grid.Controls.Add(new Label {
                Text = "Windows PowerShell    /    Nova sessão local em cada execução",
                Dock = DockStyle.Fill, ForeColor = Muted, TextAlign = ContentAlignment.MiddleLeft
            }, 0, 0);

            var directory = new TableLayoutPanel { ColumnCount = 2, Dock = DockStyle.Fill, Margin = Padding.Empty };
            directory.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            directory.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 155));
            folder.ReadOnly = true;
            folder.Text = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            folder.AccessibleName = "Pasta de trabalho";
            folder.Dock = DockStyle.Fill;
            folder.BackColor = Card;
            folder.ForeColor = ForeColor;
            folder.BorderStyle = BorderStyle.FixedSingle;
            folder.Margin = new Padding(3, 8, 8, 3);
            directory.Controls.Add(folder, 0, 0);
            browse = MakeButton("Escolher pasta", false, (s, e) => ChooseDirectory());
            directory.Controls.Add(browse, 1, 0);
            grid.Controls.Add(directory, 0, 1);
            foreach (var box in new[] { editor, output })
            {
                box.Dock = DockStyle.Fill;
                box.Multiline = true;
                box.ScrollBars = ScrollBars.Both;
                box.WordWrap = false;
                box.Font = new Font("Consolas", 10.5f);
                box.BorderStyle = BorderStyle.None;
                box.BackColor = Card;
                box.ForeColor = ForeColor;
            }
            editor.AccessibleName = "Comando PowerShell";
            editor.MaxLength = 8192;
            editor.KeyDown += (s, e) => {
                if (e.Control && e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Submit(); }
            };
            output.AccessibleName = "Resultado da execução";
            output.ReadOnly = true;
            output.Text = "O comando e o resultado ficam neste painel. O PowerShell pode registar a atividade.";
            grid.Controls.Add(editor, 0, 2);
            var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, Margin = Padding.Empty };
            run = MakeButton("Executar   Ctrl+Enter", true, (s, e) => Submit());
            run.Width = 210;
            cancel = MakeButton("Parar", false, (s, e) => Stop());
            cancel.Enabled = false;
            buttons.Controls.AddRange(new Control[] { run, cancel, MakeButton("Limpar", false, (s, e) => {
                output.Clear();
                if (active == null) editor.Clear();
            }) });
            grid.Controls.Add(buttons, 0, 3);
            grid.Controls.Add(output, 0, 4);
            status.Text = "Escreve um comando e confirma antes de executar.";
            status.Dock = DockStyle.Fill;
            status.ForeColor = Muted;
            status.TextAlign = ContentAlignment.MiddleLeft;
            grid.Controls.Add(status, 0, 5);
            flush.Tick += (s, e) => Drain();
            Disposed += (s, e) => { Stop(); flush.Dispose(); };
        }

        Button MakeButton(string text, bool main, EventHandler click)
        {
            var b = new Button { Text = text, AutoSize = false, Width = 145, Height = 36,
                BackColor = main ? Mint : Card, ForeColor = main ? Ink : ForeColor,
                FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand };
            b.FlatAppearance.BorderSize = 0;
            b.Click += click;
            return b;
        }

        void ChooseDirectory()
        {
            using (var dialog = new FolderBrowserDialog { SelectedPath = folder.Text,
                Description = "Escolhe uma pasta local para executar o comando" })
            {
                if (dialog.ShowDialog(this) == DialogResult.OK) folder.Text = dialog.SelectedPath;
            }
        }

        public void Stop()
        {
            var cts = active;
            if (cts != null) cts.Cancel();
        }

        async void Submit()
        {
            string command = editor.Text, cwd = folder.Text;
            if (active != null || String.IsNullOrWhiteSpace(command)) return;
            using (var id = WindowsIdentity.GetCurrent())
            {
                if (new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator))
                {
                    status.Text = "Abre o OmniCommander sem privilégios de administrador.";
                    return;
                }
            }
            if (!Directory.Exists(cwd) || cwd.StartsWith(@"\\") ||
                new DriveInfo(Path.GetPathRoot(cwd)).DriveType == DriveType.Network)
            {
                status.Text = "Escolhe uma pasta disponível num disco local.";
                return;
            }
            string preview = command.Length <= 270 && command.Split('\n').Length <= 5 ?
                command : "Todo o conteúdo do editor (" + command.Length + " caracteres)";
            if (MessageBox.Show(this, "Executar com as permissões da tua conta?\n\n" +
                preview + "\n\nPasta de trabalho\n" + cwd + "\n\nO comando pode alterar ou apagar ficheiros. " +
                "Parar não desfaz as alterações. Os processos iniciados terminam quando a sessão fecha.",
                "Confirmar execução local", MessageBoxButtons.YesNo, MessageBoxIcon.Warning,
                MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;

            using (var cts = new CancellationTokenSource())
            {
                active = cts;
                run.Enabled = browse.Enabled = false;
                editor.ReadOnly = cancel.Enabled = true;
                output.Clear();
                clipped = false;
                status.Text = "A executar…";
                flush.Start();
                try
                {
                    int code = await Task.Run(() => Execute(command, cwd, cts.Token));
                    if (!IsDisposed) status.Text = "PowerShell terminou com o código " + code + ".";
                }
                catch (Exception ex)
                {
                    if (!IsDisposed) status.Text = "Falha na execução. " + ex.Message;
                }
                finally
                {
                    active = null;
                    if (!IsDisposed)
                    {
                        flush.Stop();
                        Drain();
                        if (cts.IsCancellationRequested) status.Text = "Execução interrompida.";
                        log(status.Text.StartsWith("Falha") ? "Falha na execução local." : status.Text);
                        if (clipped) status.Text += " Apenas os últimos caracteres estão visíveis.";
                        editor.ReadOnly = cancel.Enabled = false;
                        run.Enabled = browse.Enabled = true;
                    }
                }
            }
        }

        // Bound both the pending output and the displayed text, even for long lines.
        async Task Read(StreamReader reader)
        {
            char[] chars = new char[4096];
            int n;
            while ((n = await reader.ReadAsync(chars, 0, chars.Length).ConfigureAwait(false)) > 0)
            {
                lock (buffer)
                {
                    buffer.Append(chars, 0, n);
                    if (buffer.Length > Limit) { buffer.Remove(0, buffer.Length - Limit); clipped = true; }
                }
            }
        }

        void Drain()
        {
            string text;
            lock (buffer)
            {
                if (buffer.Length == 0) return;
                text = buffer.ToString();
                buffer.Clear();
            }
            if (output.TextLength + text.Length > Limit)
            {
                clipped = true;
                output.Select(0, output.TextLength + text.Length - Limit);
                output.SelectedText = "";
            }
            output.AppendText(text);
            output.SelectionStart = output.TextLength;
            output.ScrollToCaret();
        }

        // The fixed bootstrap reads stdin only after Job assignment. Neither the
        // user's command nor its arguments are put on the process command line.
        const string Bootstrap = "-NoLogo -NoProfile -NonInteractive -Command \"& { " +
            "[Console]::OutputEncoding = [Text.UTF8Encoding]::new($false); " +
            "$reader = [IO.StreamReader]::new([Console]::OpenStandardInput(), [Text.Encoding]::UTF8); " +
            "$source = $reader.ReadToEnd(); & ([scriptblock]::Create($source)); " +
            "if (-not $?) { exit 1 } }\"";

        int Execute(string command, string cwd, CancellationToken token)
        {
            var info = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,
                @"WindowsPowerShell\v1.0\powershell.exe"), Bootstrap) {
                WorkingDirectory = cwd, UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8
            };
            token.ThrowIfCancellationRequested();
            using (var job = CreateJobObject(IntPtr.Zero, null))
            using (var process = new Process { StartInfo = info })
            {
                var limits = new JobLimits { Flags = 0x2000 }; // KILL_ON_JOB_CLOSE
                if (job.IsInvalid || !SetInformationJobObject(job, 9, ref limits, Marshal.SizeOf(limits)))
                    throw new Win32Exception(Marshal.GetLastWin32Error());
                process.Start();
                if (!AssignProcessToJobObject(job, process.Handle))
                {
                    int error = Marshal.GetLastWin32Error();
                    process.StandardInput.Close();
                    throw new Win32Exception(error);
                }
                using (token.Register(job.Dispose))
                {
                    var stdout = Read(process.StandardOutput);
                    var stderr = Read(process.StandardError);
                    try
                    {
                        token.ThrowIfCancellationRequested();
                        byte[] bytes = Encoding.UTF8.GetBytes(command);
                        using (Stream input = process.StandardInput.BaseStream)
                            input.Write(bytes, 0, bytes.Length);
                        process.WaitForExit();
                    }
                    finally
                    {
                        job.Dispose(); // Close inherited output handles of descendants.
                        Task.WaitAll(stdout, stderr);
                    }
                    return process.ExitCode;
                }
            }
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
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern SafeFileHandle CreateJobObject(IntPtr attributes, string name);
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool SetInformationJobObject(SafeFileHandle job, int type, ref JobLimits limits, int length);
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool AssignProcessToJobObject(SafeFileHandle job, IntPtr process);
    }
}
