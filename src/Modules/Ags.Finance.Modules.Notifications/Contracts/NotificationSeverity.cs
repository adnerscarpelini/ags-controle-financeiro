namespace Ags.Finance.Modules.Notifications.Contracts;

/// <summary>Criticidade da notificação, espelho público da do domínio. A ordem dos valores é a da gravidade.</summary>
public enum NotificationSeverity
{
    /// <summary>Crítico (vermelho): algo vencido ou que pede ação imediata.</summary>
    Critical = 0,

    /// <summary>Alerta (amarelo): pede atenção hoje.</summary>
    Warning = 1,

    /// <summary>Dica (azul): informação ou sugestão.</summary>
    Info = 2,

    /// <summary>Positivo (verde): algo que deu certo.</summary>
    Positive = 3,
}
