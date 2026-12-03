using System.Text.Json;
using System.Text.Json.Serialization;
using Ags.Finance.Modules.Notifications.Contracts;
using Ags.Finance.SharedKernel;

namespace Ags.Finance.Modules.Notifications.Application.Content;

/// <summary>
/// Formato gravado na coluna <c>Content</c> (jsonb). Versionado e com valores em centavos, como o resto do banco;
/// os Contracts expõem <see cref="Money"/>. Uma versão nova precisa continuar lendo as anteriores.
/// </summary>
internal static class NotificationContentJson
{
    public const int CurrentVersion = 1;

    private static readonly JsonSerializerOptions s_options = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter() },
    };

    public static string Serialize(NotificationContent content)
    {
        var document = new Document(
            CurrentVersion,
            content.GeneratedAt,
            [.. content.Messages.Select(message => new Message(message.Severity, [.. message.Parts.Select(part => new Part(part.Text, part.Amount?.ToCents()))]))],
            [.. content.Groups.Select(group => new Group(group.Title, group.Severity, group.Total.ToCents(),
                [.. group.Items.Select(item => new Item(item.Description, item.Date, item.Amount.ToCents(), item.Detail))]))],
            content.Link is null ? null : new Link(content.Link.Href, content.Link.Label));
        return JsonSerializer.Serialize(document, s_options);
    }

    /// <summary>Lê o conteúdo gravado. Um JSON ilegível vira conteúdo vazio, para a notificação ainda abrir.</summary>
    public static NotificationContent Deserialize(string json)
    {
        Document? document;
        try
        {
            document = JsonSerializer.Deserialize<Document>(json, s_options);
        }
        catch (JsonException)
        {
            return NotificationContent.Empty;
        }

        if (document is null)
        {
            return NotificationContent.Empty;
        }

        return new NotificationContent(
            document.GeneratedAt,
            [.. (document.Messages ?? []).Select(message => new NotificationMessage(message.Severity,
                [.. (message.Parts ?? []).Select(part => new NotificationTextPart(part.Text, part.AmountCents is { } cents ? Money.FromCents(cents) : null))]))],
            [.. (document.Groups ?? []).Select(group => new NotificationGroup(group.Title ?? string.Empty, group.Severity, Money.FromCents(group.TotalCents),
                [.. (group.Items ?? []).Select(item => new NotificationGroupItem(item.Description ?? string.Empty, item.Date, Money.FromCents(item.AmountCents), item.Detail))]))],
            document.Link is { Href: { } href, Label: { } label } ? new NotificationLink(href, label) : null);
    }

    private sealed record Document(int Version, DateTimeOffset? GeneratedAt, List<Message>? Messages, List<Group>? Groups, Link? Link);

    private sealed record Message(NotificationSeverity Severity, List<Part>? Parts);

    private sealed record Part(string? Text, long? AmountCents);

    private sealed record Group(string? Title, NotificationSeverity Severity, long TotalCents, List<Item>? Items);

    private sealed record Item(string? Description, DateOnly Date, long AmountCents, string? Detail);

    private sealed record Link(string? Href, string? Label);
}
