namespace LockscreenWeather.Core;

/// <summary>Open-Meteo rejected the request (HTTP 4xx, body {"error":true,"reason":"..."}).</summary>
public sealed class OpenMeteoApiException(int statusCode, string reason)
    : ProviderApiException(statusCode, statusCode == 429 ? RejectReason.QuotaExceeded : RejectReason.Other, $"Open-Meteo HTTP {statusCode}: {reason}")
{
    public string Reason { get; } = reason;
}
