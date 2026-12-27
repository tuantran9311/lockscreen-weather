namespace LockscreenWeather.Core;

/// <summary>Thong tin du an dung khi goi API. MET Norway bat buoc User-Agent co cach lien he.</summary>
public static class ProjectInfo
{
    /// <summary>Dia chi repo cong khai. null -> du phong MET Norway TAT (khong gui request thieu lien he). Fork thi doi thanh repo cua minh.</summary>
    public static string? RepositoryUrl => "https://github.com/tuantran9311/lockscreen-weather";

    public static string? UserAgent(string version, string? repositoryUrl) =>
        string.IsNullOrWhiteSpace(repositoryUrl) ? null : $"LockscreenWeather/{version} (+{repositoryUrl})";
}
