using Ags.Finance.SharedKernel;

namespace Ags.Finance.Modules.Notifications.Contracts;

/// <summary>
/// Conteúdo estruturado de uma notificação, desenhado pela interface (nunca HTML). Os valores ficam em
/// <see cref="Money"/> para a tela formatar e ocultar como qualquer outro valor.
/// </summary>
/// <param name="GeneratedAt">Momento da geração, mostrado como "Gerada em".</param>
/// <param name="Messages">Frases soltas, como as dicas do dia.</param>
/// <param name="Groups">Grupos de itens com total, como os vencimentos.</param>
/// <param name="Link">Atalho para a tela onde agir.</param>
public sealed record NotificationContent(
    DateTimeOffset? GeneratedAt,
    IReadOnlyList<NotificationMessage> Messages,
    IReadOnlyList<NotificationGroup> Groups,
    NotificationLink? Link)
{
    public static NotificationContent Empty { get; } = new(null, [], [], null);
}

/// <summary>Uma frase, montada por partes de texto e de valor.</summary>
public sealed record NotificationMessage(NotificationSeverity Severity, IReadOnlyList<NotificationTextPart> Parts);

/// <summary>Trecho de uma frase: texto ou valor, nunca os dois.</summary>
public sealed record NotificationTextPart(string? Text, Money? Amount)
{
    public static NotificationTextPart Of(string text) => new(text, null);

    public static NotificationTextPart Of(Money amount) => new(null, amount);
}

public sealed record NotificationGroup(string Title, NotificationSeverity Severity, Money Total, IReadOnlyList<NotificationGroupItem> Items);

/// <param name="Detail">Conta, cartão ou origem e destino.</param>
public sealed record NotificationGroupItem(string Description, DateOnly Date, Money Amount, string? Detail);

public sealed record NotificationLink(string Href, string Label);
