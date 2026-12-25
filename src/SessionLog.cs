#if PONDTEST
using System;
using System.Globalization;
using System.IO;

namespace Pond
{
    // One local file per session. Readers can copy it while the helper runs.
    sealed class SessionLog : IDisposable
    {
        StreamWriter writer;
        public readonly string FileName;

        public SessionLog(string directory)
        {
            FileName=Path.Combine(directory,"pond-"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff",
                CultureInfo.InvariantCulture)+".csv");
            try
            {
                Directory.CreateDirectory(directory);
                writer=new StreamWriter(new FileStream(FileName,FileMode.CreateNew,FileAccess.Write,FileShare.Read));
                writer.AutoFlush=true;
            }
            catch(IOException) { Dispose(); }
            catch(UnauthorizedAccessException) { Dispose(); }
        }
        public bool Write(double time,string kind,double x,double y,double size,int press)
        {
            if(writer==null) return false;
            try
            {
                writer.WriteLine(string.Format(CultureInfo.InvariantCulture,
                    "{0:F3},{1},{2:F1},{3:F1},{4:F2},{5}",time,kind,x,y,size,press));
                return true;
            }
            catch(IOException) { Dispose(); }
            catch(UnauthorizedAccessException) { Dispose(); }
            return false;
        }
        public void Dispose()
        {
            if(writer==null) return;
            try { writer.Dispose(); }
            catch(IOException) {}
            catch(UnauthorizedAccessException) {}
            writer=null;
        }
    }
}
#endif
