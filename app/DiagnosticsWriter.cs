using System;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace CherryBattery {
    // A failing/locked event log must not prevent the live snapshot heartbeat.
    public sealed class DiagnosticsWriter {
        private readonly string root;
        private readonly JavaScriptSerializer serializer=new JavaScriptSerializer();
        public string LastError {get;private set;}
        public DiagnosticsWriter(string directory) {root=directory;Directory.CreateDirectory(root);}
        public bool Write(object record,bool appendEvent) {
            string json=serializer.Serialize(record);
            string currentError=null,eventError=null;
            bool currentWritten=false;
            try {AtomicWrite(Path.Combine(root,"current.json"),json);currentWritten=true;}
            catch(Exception ex){currentError=ex.GetType().Name+": "+ex.Message;}
            if(appendEvent) {
                try {
                    string path=Path.Combine(root,"events.jsonl");
                    if(File.Exists(path) && new FileInfo(path).Length>1048576) {
                        if(File.Exists(path+".1"))File.Delete(path+".1");
                        File.Move(path,path+".1");
                    }
                    File.AppendAllText(path,json+Environment.NewLine,new UTF8Encoding(false));
                } catch(Exception ex){eventError=ex.GetType().Name+": "+ex.Message;}
            }
            LastError=currentError!=null ? UiText.T("状态文件更新失败：","Could not update status file: ")+currentError : eventError!=null ? UiText.T("事件日志写入失败：","Could not write event log: ")+eventError : null;
            if(LastError!=null) {
                try {AtomicWrite(Path.Combine(root,"diagnostics-error.json"),serializer.Serialize(new {TimestampUtc=DateTime.UtcNow.ToString("o"),CurrentSnapshotWritten=currentWritten,CurrentError=currentError,EventError=eventError}));}catch{}
            }
            return currentWritten;
        }
        private static void AtomicWrite(string path,string text) {
            string temporary=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            try {
                File.WriteAllText(temporary,text,new UTF8Encoding(false));
                if(File.Exists(path))File.Replace(temporary,path,null);else File.Move(temporary,path);
            } finally {try{if(File.Exists(temporary))File.Delete(temporary);}catch{}}
        }
    }
}
