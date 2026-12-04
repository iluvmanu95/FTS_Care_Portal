using System.Text.Json;
using FTS_Care_Portal.Models;
using Microsoft.AspNetCore.Identity;

namespace FTS_Care_Portal.Data;

internal static class DemoSeed
{
    internal static void Load(PortalStore store)
    {
        using var stream = typeof(DemoSeed).Assembly.GetManifestResourceStream("FTS_Care_Portal.Data.DemoSeed.json")!;
        using var document = JsonDocument.Parse(stream);
        var root = document.RootElement;
        IEnumerable<JsonElement> Rows(string name) => root.GetProperty(name).EnumerateArray();
        var userIds = new Dictionary<string, Guid>();
        var customers = store.Customers;
        var hasher = new PasswordHasher<PortalUser>();

        foreach (var row in Rows("companies"))
        {
            var code = Text(row, "id");
            customers.Add(code, new(code, Text(row, "name"),
                row.GetProperty("services").EnumerateArray().Select(s => s.GetString()!).ToArray(), Date(row, "since"),
                Optional(row, "status") == "suspended"));
        }

        foreach (var row in Rows("users"))
        {
            var id = Guid.NewGuid();
            userIds.Add(Text(row, "id"), id);
            var user = new PortalUser(id, Text(row, "email"), Text(row, "name"), Text(row, "title"),
                Enum.Parse<PortalRole>(Text(row, "role"), ignoreCase: true), Optional(row, "company"))
            {
                Locked = Text(row, "status") == "locked",
                LastLogin = Date(row, "lastLogin"),
                IsDemo = true
            };
            user.PasswordHash = hasher.HashPassword(user, "Demo@123");
            store.Users.Add(id, user);
        }

        foreach (var row in Rows("tickets"))
        {
            var id = Text(row, "id");
            var state = Enum.GetValues<TicketState>().Single(s => s.Label() == Text(row, "state"));
            var events = row.GetProperty("events").EnumerateArray()
                .Select(e => new TicketEvent(Text(e, "by"), Text(e, "note"), Date(e, "date"))).ToArray();
            store.Tickets.Add(id, new(id, userIds[Text(row, "by")], Text(row, "company"), Text(row, "project"),
                Enum.Parse<TicketKind>(Text(row, "type"), ignoreCase: true), Text(row, "title"), Text(row, "body"),
                Optional(row, "severity"), Date(row, "date"), state, Optional(row, "employee"), events));
            store.TicketNumber = Math.Max(store.TicketNumber, Number(id));
        }

        foreach (var row in Rows("reviews"))
        {
            var id = Text(row, "id");
            store.Reviews.Add(new(id, userIds[Text(row, "by")], Text(row, "company"), Text(row, "project"),
                Optional(row, "ticket"), Text(row, "employee"), row.GetProperty("service").GetInt32(),
                row.GetProperty("staff").GetInt32(), Text(row, "note"), Date(row, "date")));
            store.ReviewNumber = Math.Max(store.ReviewNumber, Number(id));
        }

        foreach (var row in Rows("notices"))
        {
            var id = Text(row, "id");
            store.Notices.Add(id, new(id, Text(row, "kind"), Text(row, "project"), Text(row, "title"),
                Text(row, "text"), Date(row, "date")));
            store.NoticeNumber = Math.Max(store.NoticeNumber, Number(id));
        }

        store.Logs.AddRange(Rows("logs").Select(row =>
            new AccessLog(Date(row, "at"), Text(row, "email"), Optional(row, "company"), Text(row, "event"), Optional(row, "detail"))));
    }

    private static int Number(string id) => int.Parse(id.AsSpan(id.IndexOf('-') + 1), System.Globalization.CultureInfo.InvariantCulture);
    private static string Text(JsonElement row, string name) => row.GetProperty(name).GetString()!;
    private static string? Optional(JsonElement row, string name) =>
        row.TryGetProperty(name, out var field) && field.GetString() is { Length: > 0 } text ? text : null;
    private static DateTimeOffset Date(JsonElement row, string name) =>
        DateTimeOffset.Parse(Text(row, name), System.Globalization.CultureInfo.InvariantCulture,
            System.Globalization.DateTimeStyles.AssumeUniversal);
}
