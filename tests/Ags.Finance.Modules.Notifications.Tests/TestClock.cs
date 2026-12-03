namespace Ags.Finance.Modules.Notifications.Tests;

/// <summary>Relógio fixo, no fuso de São Paulo, que o teste pode avançar.</summary>
internal sealed class TestClock(DateTimeOffset now) : TimeProvider
{
    public DateTimeOffset Now { get; set; } = now;

    public override DateTimeOffset GetUtcNow() => Now;

    public override TimeZoneInfo LocalTimeZone { get; } = TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo");

    /// <summary>Meio-dia do dia informado, no fuso local.</summary>
    public static TestClock At(DateOnly day) => new(new DateTimeOffset(day.ToDateTime(new TimeOnly(12, 0)), TimeSpan.FromHours(-3)).ToUniversalTime());
}
