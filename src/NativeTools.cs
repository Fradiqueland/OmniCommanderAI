using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using Map=System.Collections.Generic.Dictionary<string,object>;
namespace Omni {
    // Native read-only tools. A client opts in by supplying one local folder.
    internal sealed class NativeTools {
        static readonly string[] TextTypes={".txt",".md",".csv",".json",".xml",".log",".cs",".py",".js",".ts",".html",".css",".toml",".yaml",".yml"};
        readonly string root;
        readonly Dictionary<string,Map> schemas=new Dictionary<string,Map>(StringComparer.Ordinal);
        public IEnumerable<Map> Schemas {get{return schemas.Values;}}
        public IEnumerable<string> Names {get{return schemas.Keys;}}
        public NativeTools(){
            Register("omni_status","Report local module availability. Does not read the desktop.",null);
            try{
                var requested=Environment.GetEnvironmentVariable("OMNI_WORKSPACE");
                if(String.IsNullOrEmpty(requested)||!Path.IsPathRooted(requested)||requested.StartsWith(@"\\")||
                   requested.IndexOfAny(new[]{'"','\r','\n'})>=0)return;
                var dir=new DirectoryInfo(requested);
                if(!dir.Exists||dir.Parent==null)return;
                for(var folder=dir;folder!=null;folder=folder.Parent){
                    if((folder.Attributes&FileAttributes.ReparsePoint)!=0)return;
                }
                root=dir.FullName;
                Register("omni_list","List up to 200 visible regular files in the approved folder. No subdirectories.",null);
                Register("omni_read_text","Read one visible UTF-8 text file up to 256 KiB from the approved folder. Only a bare filename is accepted.","name");
                Register("omni_find","Find up to 200 visible regular files whose name contains a given string.","query");
            }catch(Exception){root=null;}
        }
        void Register(string name,string description,string key){
            var properties=new Map();
            if(key!=null)properties[key]=new {type="string",minLength=1,maxLength=255};
            schemas.Add(name,new Map{
                {"name",name},{"description",description},
                {"inputSchema",new {type="object",properties,required=properties.Keys.ToArray(),additionalProperties=false}},
                {"annotations",new {readOnlyHint=true,openWorldHint=false}}
            });
        }
        static bool Allowed(FileInfo file){
            return file.Exists&&!file.Name.StartsWith(".")&&(file.Attributes&
                (FileAttributes.System|FileAttributes.ReparsePoint|FileAttributes.Hidden|FileAttributes.Directory))==0;
        }
        static string Arg(Map data,string key){
            object item;
            if(data==null||data.Count!=1||!data.TryGetValue(key,out item)||!(item is string)||
                String.IsNullOrWhiteSpace((string)item)||((string)item).Length>255)throw new ArgumentException();
            return (string)item;
        }
        public object Call(object id,string name,Map data){
            string result;
            bool failed=false;
            try{
                if(!schemas.ContainsKey(name))throw new ArgumentException();
                var json=new JavaScriptSerializer();
                if(name=="omni_status")result=json.Serialize(new {version="0.1.0",workspace=root!=null,voice=Runtime.HasVoice,freefall=Runtime.Freefall});
                else{
                    for(var dir=new DirectoryInfo(root);dir!=null;dir=dir.Parent)
                        if((dir.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException();
                    if(name=="omni_read_text"){
                        string file=Arg(data,"name");
                        if(file.IndexOfAny(Path.GetInvalidFileNameChars())!=-1||file.IndexOfAny(new[]{'/', '\\',':'})!=-1||
                           file.Trim()!=file||!TextTypes.Contains(Path.GetExtension(file),StringComparer.OrdinalIgnoreCase))
                            throw new ArgumentException();
                        var info=new DirectoryInfo(root).EnumerateFiles().FirstOrDefault(f=>f.Name==file);
                        if(info==null||!Allowed(info)||info.Length>262144)throw new IOException();
                        using(var stream=info.Open(FileMode.Open,FileAccess.Read,FileShare.Read)){
                            if(stream.Length>262144)throw new IOException();
                            using(var reader=new StreamReader(stream,new UTF8Encoding(false,true),false)){
                                result=reader.ReadToEnd();
                                if(result.IndexOf('\0')>=0)throw new IOException();
                            }
                        }
                    }else{
                        string query=name=="omni_find"?Arg(data,"query"):"";
                        var rows=new DirectoryInfo(root).EnumerateFiles().Where(f=>Allowed(f)&&f.Name.IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0)
                            .Take(200).Select(f=>new {name=f.Name,bytes=f.Length}).ToArray();
                        result=json.Serialize(rows);
                    }
                }
            }catch(Exception){
                failed=true;result="Ficheiro ou argumento inválido, em uso ou fora do âmbito autorizado.";
            }
            return new {jsonrpc="2.0",id,result=new {isError=failed,content=new[]{new {type="text",text=result}}}};
        }
    }
}
