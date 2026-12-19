using System;
using System.IO;
using System.Web.Script.Serialization;

namespace Omni
{
    // Generate snippets, never read or rewrite an AI client's own config.
    internal static class Profiles
    {
        public static readonly string[] Names = {
            "Codex", "Claude Desktop", "Gemini CLI", "Cursor", "VS Code",
            "Claude Code", "Windsurf", "Zed", "OpenCode", "JSON · stdio"
        };

        public static string Format(int index, string executable, bool lite=false, string folder=null)
        {
            if (String.IsNullOrWhiteSpace(executable) || !Path.IsPathRooted(executable) ||
                executable.IndexOfAny(new[] { '\r', '\n', '\0', '"' }) >= 0)
                throw new ArgumentException("Indica o caminho completo para o executável.", "executable");

            // JSON string escaping is also valid for TOML basic strings containing Windows paths.
            var path = new JavaScriptSerializer().Serialize(executable);
            string value = folder==null ? null : new JavaScriptSerializer().Serialize(folder);
            if (index == 0)
                return "[mcp_servers.omnicommander]\r\n" +
                    "command = " + path + "\r\n" +
                    "args = [\""+(lite?"--mcp-lite":"--mcp")+"\"]\r\n" +
                    "startup_timeout_sec = 35\r\n" +
                    "tool_timeout_sec = 150" + (folder==null?"":"\r\nenv = { OMNI_WORKSPACE = "+value+" }");

            string section = "mcpServers";
            string fields = "\"command\": " + path + ",\r\n      \"args\": [\"--mcp\"]";
            switch (index)
            {
                case 1: case 3: case 6: case 9:
                    break;
                case 2:
                    fields += ",\r\n      \"timeout\": 150000";
                    break;
                case 4:
                    section = "servers";
                    goto case 5;
                case 5:
                    fields = "\"type\": \"stdio\",\r\n      " + fields;
                    break;
                case 7:
                    section = "context_servers";
                    break;
                case 8:
                    section = "mcp";
                    fields = "\"type\": \"local\",\r\n      \"command\": [" + path + ", \"--mcp\"],\r\n" +
                             "      \"timeout\": 150000";
                    break;
                default:
                    throw new ArgumentOutOfRangeException("index");
            }
            if(lite) fields=fields.Replace("\"--mcp\"","\"--mcp-lite\"");
            if(folder!=null) fields+=",\r\n      \""+(index==8?"environment":"env")+"\": { \"OMNI_WORKSPACE\": "+value+" }";
            return "{\r\n  \"" + section + "\": {\r\n    \"omnicommander\": {\r\n      " +
                   fields + "\r\n    }\r\n  }\r\n}";
        }
    }
}
