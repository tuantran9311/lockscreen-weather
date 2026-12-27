namespace LockscreenWeather.Core;

/// <summary>Project information used when calling APIs. MET Norway requires a User-Agent with a way to make contact.</summary>
public static class ProjectInfo
{
    /// <summary>Address of the public repository. null -> the MET Norway backup is OFF (no request is sent without contact information). Forks: change it to your own repository.</summary>
    public static string? RepositoryUrl => "https://github.com/tuantran9311/lockscreen-weather";

    public static string? UserAgent(string version, string? repositoryUrl) =>
        string.IsNullOrWhiteSpace(repositoryUrl) ? null : $"LockscreenWeather/{version} (+{repositoryUrl})";
}
