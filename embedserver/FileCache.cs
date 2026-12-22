namespace embedserver
{
    /// <summary>Housekeeping for folders that only hold files we can always rebuild (merged videos, gifs).</summary>
    public static class FileCache
    {
        /// <summary>Marks a file as recently used, so Trim deletes it last.</summary>
        public static void Touch(string path)
        {
            try { File.SetLastAccessTimeUtc(path, DateTime.UtcNow); } catch { }
        }

        /// <summary>Deletes the least recently used files until the folder is back under the size limit.</summary>
        public static void Trim(string folder, string pattern, long maxBytes, string label)
        {
            try
            {
                var files = new DirectoryInfo(folder).GetFiles(pattern)
                    .Where(f => !f.Name.Contains(".tmp."))   // still being written
                    .OrderBy(f => f.LastAccessTimeUtc)
                    .ToList();

                long total = files.Sum(f => f.Length);
                foreach (FileInfo file in files)
                {
                    if (total <= maxBytes) break;

                    long size = file.Length;
                    file.Delete();
                    total -= size;
                    Console.WriteLine($"{label} cache: removed {file.Name}");
                }
            }
            catch (Exception e)
            {
                Console.WriteLine($"{label} cache cleanup failed: {e.Message}");
            }
        }
    }
}
