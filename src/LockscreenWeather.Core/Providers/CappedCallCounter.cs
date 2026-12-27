using System.Globalization;
using System.Text;

namespace LockscreenWeather.Core;

/// <summary>
/// Hard limit of calls/day (UTC), shared by 2 processes through 1 file opened exclusively. Going over the limit may cost money, so
/// every uncertain case (file stays locked, cannot be written, broken content) returns false = do NOT send.
/// </summary>
public sealed class CappedCallCounter(string path, int cap, TimeProvider time)
{
    public bool TryTake()
    {
        string today = time.GetUtcNow().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        for (int attempt = 0; attempt < 50; attempt++)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                using var file = new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
                using var reader = new StreamReader(file, Encoding.ASCII, false, 256, leaveOpen: true);
                string text = reader.ReadToEnd();
                int used = 0;
                if (text.Length > 0)
                {
                    var parts = text.Split(' ');
                    // Broken -> locked for the rest of today, counting starts again tomorrow.
                    if (parts.Length != 2 || parts[0].Length != today.Length || !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out int n)) used = cap;
                    else if (string.CompareOrdinal(parts[0], today) >= 0) (today, used) = (parts[0], n); // PC clock set back: keep the old day
                }
                bool ok = used < cap;
                file.SetLength(0);
                file.Write(Encoding.ASCII.GetBytes($"{today} {(ok ? used + 1 : used)}"));
                file.Flush(flushToDisk: true);
                return ok;
            }
            catch (IOException)
            {
                Thread.Sleep(20);
            }
            catch (UnauthorizedAccessException)
            {
                return false;
            }
        }
        return false;
    }
}
