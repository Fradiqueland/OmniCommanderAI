using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace Omni
{
    // Local plan executor. Never interprets text as shell commands or expands environment variables.
    internal static class LocalSteps
    {
        const int Limit = 1024 * 1024, Display = 3450;
        const FileAttributes Excluded = FileAttributes.Hidden | FileAttributes.System | FileAttributes.ReparsePoint;
        static readonly string[] TextTypes = { ".txt", ".md", ".csv", ".tsv", ".log", ".json" };
        static readonly string[] Media = { ".pdf", ".png", ".jpg", ".jpeg", ".gif", ".webp", ".bmp",
            ".tif", ".tiff", ".heic", ".mp3", ".wav", ".m4a", ".flac", ".ogg", ".mp4", ".mov", ".mkv", ".avi", ".webm" };
        static readonly UTF8Encoding Utf8 = new UTF8Encoding(false, true);

        static InvalidOperationException Invalid(string message) { return new InvalidOperationException(message); }

        static bool Visible(FileSystemInfo item)
        {
            return !item.Name.StartsWith(".", StringComparison.Ordinal) && (item.Attributes & Excluded) == 0;
        }

        static DirectoryInfo Root(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || !Path.IsPathRooted(path) ||
                path.StartsWith(@"\\") || path.StartsWith("//") ||
                (Path.DirectorySeparatorChar == '\\' && Path.GetPathRoot(path).Length != 3))
                throw Invalid("Escolhe uma pasta local de trabalho.");
            var dir = new DirectoryInfo(path);
            if (!dir.Exists || dir.Parent == null || !Visible(dir))
                throw Invalid("Escolhe uma pasta de trabalho visível e existente.");
            for (var p = dir.Parent; p != null; p = p.Parent)
                if ((p.Attributes & FileAttributes.ReparsePoint) != 0)
                    throw Invalid("A pasta de trabalho não pode atravessar ligações.");
            return dir;
        }

        static bool ValidPart(string name)
        {
            if (string.IsNullOrWhiteSpace(name) || name.StartsWith(".") || name.EndsWith(".") ||
                name.Trim() != name || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
                name.IndexOfAny(new[] { ':', '\\', '/', '*', '?', '"', '|', '<', '>' }) >= 0 ||
                name.Any(c => char.IsControl(c) || char.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.Format))
                return false;
            string stem = name.Split('.')[0].TrimEnd().ToUpperInvariant();
            return stem != "CON" && stem != "NUL" && stem != "PRN" && stem != "AUX" &&
                stem != "CONIN$" && stem != "CONOUT$" &&
                !((stem.StartsWith("COM") || stem.StartsWith("LPT")) && stem.Length == 4 && "0123456789¹²³".Contains(stem[3]));
        }

        // Match actual directory entries. Do not follow DOS aliases or accept paths to alternate data streams.
        static string Resolve(DirectoryInfo root, string path, bool directory, bool creating, CancellationToken stop)
        {
            if (path.Length == 0 && directory && !creating) return root.FullName;
            string[] parts = path.Split('/', '\\');
            var current = root;
            for (int i = 0; i < parts.Length; ++i)
            {
                stop.ThrowIfCancellationRequested();
                string part = parts[i];
                if (!ValidPart(part)) throw Invalid("Usa um caminho relativo, sem ligações, nomes ocultos ou segmentos especiais.");
                bool last = i == parts.Length - 1;
                FileSystemInfo entry = null;
                foreach (var item in current.EnumerateFileSystemInfos())
                {
                    stop.ThrowIfCancellationRequested();
                    if (item.Name.Equals(part, StringComparison.OrdinalIgnoreCase)) { entry = item; break; }
                }
                if (last && creating)
                {
                    if (entry != null) throw Invalid("Já existe um elemento no destino. Escolhe um nome novo.");
                    return Path.Combine(current.FullName, part);
                }
                if (entry == null || !Visible(entry) || (entry is DirectoryInfo) != (!last || directory))
                    throw Invalid("O elemento não existe, está oculto ou não é do tipo esperado.");
                if (last) return entry.FullName;
                current = (DirectoryInfo)entry;
            }
            throw Invalid("Indica um nome válido.");
        }

        static string Short(string text)
        {
            if (text.Length <= Display) return text;
            int n = char.IsHighSurrogate(text[Display - 1]) ? Display - 1 : Display;
            return text.Substring(0, n) + "\r\n… Resultado abreviado.";
        }

        static string Files(DirectoryInfo start, string term, CancellationToken stop)
        {
            var dirs = new Stack<DirectoryInfo>();
            dirs.Push(start);
            var result = new StringBuilder();
            int skipped = 0;
            while (dirs.Count > 0)
            {
                stop.ThrowIfCancellationRequested();
                var dir = dirs.Pop();
                try
                {
                    dir.Refresh();
                    if (!Visible(dir)) continue;
                    foreach (var entry in dir.EnumerateFileSystemInfos())
                    {
                        stop.ThrowIfCancellationRequested();
                        if (!Visible(entry) || !ValidPart(entry.Name)) continue;
                        var child = entry as DirectoryInfo;
                        if (term != null && child != null) dirs.Push(child);
                        if (term != null && entry.Name.IndexOf(term, StringComparison.OrdinalIgnoreCase) < 0) continue;
                        result.Append(entry.FullName.Substring(start.FullName.TrimEnd(Path.DirectorySeparatorChar).Length + 1));
                        if (child != null) result.Append(Path.DirectorySeparatorChar);
                        result.AppendLine();
                        if (result.Length > Display) return Short(result.ToString());
                    }
                }
                catch (UnauthorizedAccessException) { if (dir == start) throw; skipped++; }
                catch (IOException) { if (dir == start) throw; skipped++; }
            }
            if (result.Length == 0) result.AppendLine("Sem resultados.");
            if (skipped > 0) result.AppendLine("Pastas inacessíveis ignoradas: " + skipped);
            return Short(result.ToString().TrimEnd());
        }

        static string Read(string file, CancellationToken stop)
        {
            using (var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                if (stream.Length > Limit) throw Invalid("A leitura está limitada a 1 MiB.");
                byte[] bytes = new byte[stream.Length];
                for (int offset = 0; offset < bytes.Length;)
                {
                    stop.ThrowIfCancellationRequested();
                    int n = stream.Read(bytes, offset, Math.Min(bytes.Length - offset, 32768));
                    if (n == 0) throw Invalid("O ficheiro mudou durante a leitura.");
                    offset += n;
                }
                string text = Utf8.GetString(bytes).TrimStart('\ufeff');
                if (text.IndexOf('\0') >= 0) throw Invalid("Aceita-se apenas texto UTF-8.");
                return text.Length == 0 ? "Ficheiro vazio." : Short(text);
            }
        }

        static string Processes(CancellationToken stop)
        {
            var result = new StringBuilder();
            int session;
            using (var self = Process.GetCurrentProcess()) session = self.SessionId;
            var processes = Process.GetProcesses();
            try
            {
                foreach (var p in processes)
                {
                    stop.ThrowIfCancellationRequested();
                    try
                    {
                        if (p.SessionId == session) result.Append(p.ProcessName).Append("  ·  ").AppendLine(p.Id.ToString());
                        if (result.Length > Display) break;
                    }
                    catch (InvalidOperationException) { }
                    catch (System.ComponentModel.Win32Exception) { }
                }
            }
            finally { foreach (var p in processes) p.Dispose(); }
            return Short(result.ToString().TrimEnd());
        }

        delegate uint Progress(long total, long amount, long streamSize, long streamBytes, uint number,
            uint reason, IntPtr source, IntPtr target, IntPtr state);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool CopyFileEx(string from, string to, Progress progress, IntPtr state, IntPtr cancel, uint flags);

        static void Copy(string from, string to, CancellationToken stop)
        {
            stop.ThrowIfCancellationRequested();
            if (Environment.OSVersion.Platform != PlatformID.Win32NT) { File.Copy(from, to, false); return; }
            // COPY_FILE_FAIL_IF_EXISTS. PROGRESS_CANCEL removes only this incomplete copy.
            if (!CopyFileEx(from, to, delegate { return stop.IsCancellationRequested ? 1u : 0u; }, IntPtr.Zero, IntPtr.Zero, 1))
            {
                stop.ThrowIfCancellationRequested();
                throw Invalid("Não foi possível copiar. Verifica o destino e as permissões.");
            }
        }

        public static string Run(string root, string operation, string input, string dest, CancellationToken stop)
        {
            stop.ThrowIfCancellationRequested();
            input = input ?? "";
            dest = dest ?? "";
            try
            {
                if (operation == "processes") return Processes(stop);
                var dir = Root(root);
                switch (operation)
                {
                    case "list": return Files(new DirectoryInfo(Resolve(dir, input, true, false, stop)), null, stop);
                    case "find":
                        if (string.IsNullOrWhiteSpace(input)) throw Invalid("Indica parte do nome a procurar.");
                        return Files(dir, input, stop);
                    case "read": return Read(Resolve(dir, input, false, false, stop), stop);
                    case "mkdir":
                        string folder = Resolve(dir, input, true, true, stop);
                        stop.ThrowIfCancellationRequested();
                        Directory.CreateDirectory(folder);
                        return Short("Pasta criada • " + input);
                    case "write":
                        string file = Resolve(dir, input, false, true, stop);
                        if (!TextTypes.Contains(Path.GetExtension(file), StringComparer.OrdinalIgnoreCase) ||
                            dest.IndexOf('\0') >= 0 || Utf8.GetByteCount(dest) > Limit)
                            throw Invalid("Escolhe um novo ficheiro de texto UTF-8 até 1 MiB (.txt, .md, .csv, .tsv, .log ou .json).");
                        byte[] bytes = Utf8.GetBytes(dest);
                        stop.ThrowIfCancellationRequested();
                        using (var stream = new FileStream(file, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                            stream.Write(bytes, 0, bytes.Length);
                        return Short("Texto guardado • " + input);
                    case "move":
                    case "copy":
                        string from = Resolve(dir, input, false, false, stop);
                        string to = Resolve(dir, dest, false, true, stop);
                        string ext = Path.GetExtension(from);
                        if (!TextTypes.Concat(Media).Contains(ext, StringComparer.OrdinalIgnoreCase) ||
                            !string.Equals(ext, Path.GetExtension(to), StringComparison.OrdinalIgnoreCase))
                            throw Invalid("Escolhe texto, PDF, imagem, áudio ou vídeo e mantém a extensão original.");
                        stop.ThrowIfCancellationRequested();
                        if (operation == "copy") Copy(from, to, stop);
                        else File.Move(from, to);
                        return Short((operation == "copy" ? "Ficheiro copiado • " : "Ficheiro movido • ") + dest);
                    default: throw Invalid("Operação local desconhecida.");
                }
            }
            catch (UnauthorizedAccessException) { throw Invalid("Sem autorização para aceder a este elemento."); }
            catch (IOException) { throw Invalid("Não foi possível concluir a operação. Verifica o caminho e se o destino está livre."); }
            catch (ArgumentException) { throw Invalid("Verifica os nomes dos ficheiros e a codificação UTF-8."); }
            catch (NotSupportedException) { throw Invalid("O caminho indicado não é suportado."); }
        }

        public static bool Test()
        {
            string root = Path.Combine(Path.GetTempPath(), "omni-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            var stop = CancellationToken.None;
            try
            {
                Run(root, "mkdir", "pasta", null, stop);
                Run(root, "write", "a.txt", "Olá", stop);
                Run(root, "copy", "a.txt", "b.txt", stop);
                Run(root, "move", "b.txt", "pasta/c.txt", stop);
                if (Run(root, "read", "pasta/c.txt", null, stop) != "Olá" ||
                    !Run(root, "find", "C.TXT", null, stop).Contains("c.txt") ||
                    !Run(root, "list", "", null, stop).Contains("a.txt")) return false;
                foreach (string forbidden in new[] { "a.txt", "../a.txt", ".oculto.txt", "x.cmd", "a.txt:novo.txt", "CON.txt" })
                {
                    try { Run(root, "write", forbidden, "X", stop); return false; }
                    catch (InvalidOperationException) { }
                }
                try { Run(root, "find", "a", "", new CancellationToken(true)); return false; }
                catch (OperationCanceledException) { return true; }
            }
            finally
            {
                // Remove only test artefacts in this private, unique directory.
                foreach (string file in new[] { "a.txt", "b.txt", "pasta/c.txt" }) File.Delete(Path.Combine(root, file));
                string dir = Path.Combine(root, "pasta");
                if (Directory.Exists(dir)) Directory.Delete(dir);
                Directory.Delete(root);
            }
        }
    }
}
