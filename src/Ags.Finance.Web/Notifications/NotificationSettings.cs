using System.Globalization;

namespace Ags.Finance.Web.Notifications;

/// <summary>Configuração da rotina de notificações (<c>Notifications:*</c>, variáveis <c>Notifications__*</c>).</summary>
/// <param name="ScheduleTime">Horário diário da rotina, no fuso de negócio. Padrão 03:00, depois do backup das 02:00.</param>
/// <param name="Warning">Aviso para o log quando o horário configurado é inválido e o padrão foi usado.</param>
internal sealed record NotificationSettings(TimeOnly ScheduleTime, string? Warning = null)
{
    public const string DefaultScheduleTime = "03:00";

    public static TimeOnly DefaultTime { get; } = TimeOnly.ParseExact(DefaultScheduleTime, "HH:mm", CultureInfo.InvariantCulture);

    /// <summary>Um horário inválido não impede a aplicação de subir: usa 03:00 e devolve o aviso.</summary>
    public static NotificationSettings FromConfiguration(IConfiguration configuration)
    {
        var raw = configuration["Notifications:ScheduleTime"];
        if (string.IsNullOrWhiteSpace(raw))
        {
            return new NotificationSettings(DefaultTime);
        }

        return TimeOnly.TryParseExact(raw.Trim(), "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var time)
            ? new NotificationSettings(time)
            : new NotificationSettings(DefaultTime, $"Notifications:ScheduleTime deve estar no formato HH:mm, mas veio '{raw}'. Usando {DefaultScheduleTime}.");
    }
}
