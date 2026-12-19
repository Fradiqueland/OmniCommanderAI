using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Forms;
using System.Threading;

namespace Omni {
    // Only top-level files created since the task started. No traversal, replacements or deletion.
    internal sealed class ImportPlan {
        readonly string source, destination;
        readonly HashSet<string> before;
        static readonly string[] permitted={".jpg",".jpeg",".png",".gif",".webp",".bmp",".pdf",".txt",".csv",".mp3",".wav",".mp4",".webm"};
        static bool Accept(string f) {
            return permitted.Contains(Path.GetExtension(f),StringComparer.OrdinalIgnoreCase)
                &&(File.GetAttributes(f)&(FileAttributes.ReparsePoint|FileAttributes.Hidden|FileAttributes.System))==0;
        }
        public ImportPlan(string input,string output){
            source=Path.GetFullPath(input);
            destination=Path.GetFullPath(output);
            if(String.Equals(source,destination,StringComparison.OrdinalIgnoreCase))throw new IOException("Escolhe pastas diferentes.");
            before=new HashSet<string>(Directory.GetFiles(source),StringComparer.OrdinalIgnoreCase);
        }
        public string[] Added(){
            return Directory.EnumerateFiles(source).Where(f=>!before.Contains(f)&&Accept(f)).Take(101).ToArray();
        }
        public void Copy(string file,CancellationToken cancel){
            var info=new FileInfo(file);
            if(!String.Equals(info.DirectoryName,source,StringComparison.OrdinalIgnoreCase)||before.Contains(file)||!Accept(file))
                throw new IOException("A seleção mudou.");
            string name=Path.Combine(destination,info.Name);
            using(var src=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read)){
                if(src.Length>1024L*1024*1024)throw new IOException("Limite de 1 GiB por ficheiro.");
                var temp=Path.Combine(destination,".omni-"+Guid.NewGuid().ToString("N")+".tmp");
                using(var dst=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                    try{
                        int count;
                        var buf=new byte[65536];
                        while((count=src.Read(buf,0,buf.Length))>0){cancel.ThrowIfCancellationRequested();dst.Write(buf,0,count);}
                        dst.Close();
                        File.Move(temp,name);
                    }finally{dst.Close();if(File.Exists(temp))File.Delete(temp);}
                }
            }
        }
        public static bool Test(){
            string root=Path.Combine(Path.GetTempPath(),"omni-test-"+Guid.NewGuid().ToString("N"));
            string dest=Path.Combine(root,"out");
            Directory.CreateDirectory(dest);
            try{
                File.WriteAllText(Path.Combine(root,"antes.txt"),"antes");
                var job=new ImportPlan(root,dest);
                var added=Path.Combine(root,"novo.txt");
                File.WriteAllText(added,"novo");
                File.WriteAllText(Path.Combine(root,"ignorar.exe"),"");
                if(job.Added().Single()!=added)return false;
                job.Copy(added,CancellationToken.None);
                try{job.Copy(added,CancellationToken.None);return false;}catch(IOException){}
                return File.ReadAllText(Path.Combine(dest,"novo.txt"))=="novo";
            }finally{Directory.Delete(root,true);}
        }
    }
}
