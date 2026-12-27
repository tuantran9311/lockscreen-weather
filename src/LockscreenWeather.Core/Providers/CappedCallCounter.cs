using System.Globalization;
using System.Text;

namespace LockscreenWeather.Core;

/// <summary>
/// Tran cung luot/ngay (UTC), dung chung giua 2 tien trinh qua 1 file mo doc quyen. Vuot tran co the mat tien nen
/// moi truong hop khong chac chan (file bi khoa mai, khong ghi duoc, noi dung hong) deu tra false = KHONG gui.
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
                    // Hong -> khoa het hom nay, mai tu tinh lai.
                    if (parts.Length != 2 || parts[0].Length != today.Length || !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out int n)) used = cap;
                    else if (string.CompareOrdinal(parts[0], today) >= 0) (today, used) = (parts[0], n); // dong ho may lui: giu ngay cu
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
