using System.Runtime.InteropServices;

namespace CLISimplified.Classes
{
    /// <summary>
    /// Sends files and folders to the Windows Recycle Bin instead of deleting them permanently.
    /// </summary>
    public static class RecycleBin
    {
        private const uint FO_DELETE = 0x0003;
        private const ushort FOF_SILENT = 0x0004;
        private const ushort FOF_NOCONFIRMATION = 0x0010;
        private const ushort FOF_ALLOWUNDO = 0x0040;
        private const ushort FOF_NOERRORUI = 0x0400;
        private const ushort FOF_WANTNUKEWARNING = 0x4000; // warn if the item can't be recycled and would be deleted for good

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct SHFILEOPSTRUCT
        {
            public IntPtr hwnd;
            public uint wFunc;
            public string pFrom;
            public string? pTo;
            public ushort fFlags;
            [MarshalAs(UnmanagedType.Bool)] public bool fAnyOperationsAborted;
            public IntPtr hNameMappings;
            public string? lpszProgressTitle;
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern int SHFileOperation(ref SHFILEOPSTRUCT lpFileOp);

        public static bool IsSupported => OperatingSystem.IsWindows();

        /// <summary>Moves the item to the Recycle Bin. Throws if it fails.</summary>
        public static void Send(string fullPath)
        {
            if (!IsSupported)
                throw new PlatformNotSupportedException("The Recycle Bin is only available on Windows.");

            var op = new SHFILEOPSTRUCT
            {
                wFunc = FO_DELETE,
                pFrom = fullPath + "\0\0", // the API expects a double-null-terminated list
                fFlags = FOF_ALLOWUNDO | FOF_NOCONFIRMATION | FOF_SILENT | FOF_NOERRORUI | FOF_WANTNUKEWARNING,
            };

            int result = SHFileOperation(ref op);
            if (op.fAnyOperationsAborted)
                throw new IOException("The delete was cancelled.");
            if (result != 0)
                throw new IOException($"Windows could not move it to the Recycle Bin (code {result}). It may be open in another program.");
        }

        /// <summary>
        /// Puts an item that was sent to the Recycle Bin back where it was.
        /// Each deleted item is stored as a pair in "&lt;drive&gt;\$Recycle.Bin\&lt;user&gt;\":
        /// $Rxxxxxx (the item itself) and $Ixxxxxx (its original path and deletion time).
        /// </summary>
        public static void Restore(string originalPath)
        {
            if (!IsSupported)
                throw new PlatformNotSupportedException("The Recycle Bin is only available on Windows.");

            string name = Path.GetFileName(originalPath);
            string? root = Path.GetPathRoot(originalPath);
            string binRoot = Path.Combine(root ?? "", "$Recycle.Bin");
            var options = new EnumerationOptions { IgnoreInaccessible = true, AttributesToSkip = 0 };

            string? bestInfoFile = null;
            DateTime bestTime = DateTime.MinValue;

            if (!string.IsNullOrEmpty(root) && Directory.Exists(binRoot))
            {
                foreach (var userBin in Directory.EnumerateDirectories(binRoot, "*", options))
                {
                    List<string> infoFiles;
                    try { infoFiles = Directory.EnumerateFiles(userBin, "$I*", options).ToList(); }
                    catch { continue; }

                    foreach (var infoFile in infoFiles)
                    {
                        if (TryReadInfo(infoFile, out string path, out DateTime deletedAt)
                            && string.Equals(path, originalPath, StringComparison.OrdinalIgnoreCase)
                            && deletedAt > bestTime)
                        {
                            bestTime = deletedAt;
                            bestInfoFile = infoFile;
                        }
                    }
                }
            }

            if (bestInfoFile == null)
                throw new IOException($"I couldn't find '{name}' in the Recycle Bin. It may have been emptied or restored already.");

            if (File.Exists(originalPath) || Directory.Exists(originalPath))
                throw new IOException($"Something called '{name}' is already in that folder, so I didn't replace it.");

            string dataPath = Path.Combine(Path.GetDirectoryName(bestInfoFile)!, "$R" + Path.GetFileName(bestInfoFile)[2..]);
            Directory.CreateDirectory(Path.GetDirectoryName(originalPath)!);

            if (Directory.Exists(dataPath)) Directory.Move(dataPath, originalPath);
            else if (File.Exists(dataPath)) File.Move(dataPath, originalPath);
            else throw new IOException($"I couldn't find '{name}' in the Recycle Bin. It may have been emptied.");

            try { File.Delete(bestInfoFile); } catch { /* harmless leftover */ }
        }

        private static bool TryReadInfo(string infoFile, out string originalPath, out DateTime deletedAt)
        {
            originalPath = "";
            deletedAt = DateTime.MinValue;
            try
            {
                byte[] data = File.ReadAllBytes(infoFile);
                if (data.Length < 28) return false;

                long version = BitConverter.ToInt64(data, 0);
                deletedAt = DateTime.FromFileTime(BitConverter.ToInt64(data, 16));

                if (version == 1) // Windows Vista / 7 / 8: fixed 260-character path
                {
                    originalPath = System.Text.Encoding.Unicode.GetString(data, 24, Math.Min(520, data.Length - 24));
                }
                else if (version == 2) // Windows 10 / 11: length-prefixed path
                {
                    int chars = BitConverter.ToInt32(data, 24);
                    originalPath = System.Text.Encoding.Unicode.GetString(data, 28, Math.Min(chars * 2, data.Length - 28));
                }
                else return false;

                int end = originalPath.IndexOf('\0');
                if (end >= 0) originalPath = originalPath[..end];
                return originalPath.Length > 0;
            }
            catch
            {
                return false;
            }
        }
    }
}
