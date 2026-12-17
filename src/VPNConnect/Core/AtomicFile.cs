using System.IO;

namespace VPNConnect.Core
{
    /// <summary>
    /// Crash-safe file writes. Ending the app mid-write (End Task, power loss) leaves either the old or the new
    /// file, never an empty one that reads as "no settings".
    /// </summary>
    public static class AtomicFile
    {
        /// <summary>Writes to a temp file, flushes it to disk, then swaps it in, keeping the previous copy as .bak.</summary>
        public static void Write(string path, byte[] data)
        {
            var tmp = path + ".tmp";
            using (var f = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                f.Write(data, 0, data.Length);
                f.Flush(true);
            }
            if (File.Exists(path)) File.Replace(tmp, path, path + ".bak", true);
            else File.Move(tmp, path);
        }

        /// <summary>The newest intact copy: the file itself, else the .bak left by the last successful write.</summary>
        public static string ReadablePath(string path)
        {
            if (File.Exists(path) && new FileInfo(path).Length > 0) return path;
            var bak = path + ".bak";
            return File.Exists(bak) && new FileInfo(bak).Length > 0 ? bak : path;
        }
    }
}
