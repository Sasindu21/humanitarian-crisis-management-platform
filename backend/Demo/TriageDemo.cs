using System.Text.Json;
using System.Text.RegularExpressions;

namespace HumanitarianCrisis.Api.Demo;

internal static class TriageDemo
{
    private static readonly string[] Categories = ["Food", "Water", "Medicine", "Shelter", "Rescue"];
    private static readonly string[] Priorities = ["Low", "Medium", "High", "Critical"];
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    public static void MapTriageDemo(this WebApplication app)
    {
        var path = app.Configuration["DemoDataPath"]
            ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "HUMANAID", "demo-requests.json");
        var gate = new object();
        var rows = File.Exists(path)
            ? JsonSerializer.Deserialize<List<Case>>(File.ReadAllText(path), Json) ?? []
            : [];

        void Save(List<Case> next)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
            var temporaryPath = path + ".tmp";
            File.WriteAllText(temporaryPath, JsonSerializer.Serialize(next, Json));
            File.Move(temporaryPath, path, overwrite: true);
            rows = next;
        }

        var api = app.MapGroup("/api/demo/requests");
        api.MapGet("", () =>
        {
            lock (gate) return Results.Ok(rows.ToArray());
        });

        api.MapPost("", (Submission input) =>
        {
            var location = input.Location?.Trim() ?? "";
            var description = input.Description?.Trim() ?? "";
            if (!Categories.Contains(input.Category) || location.Length is < 1 or > 120
                || description.Length is < 10 or > 2000 || input.People is < 1 or > 100000)
                return Results.BadRequest(new { message = "Choose a request type, enter a location and at least 10 characters of description, and enter 1–100,000 affected people." });

            var request = new Case(Guid.NewGuid(), input.Category!, location, description, input.People,
                DateTimeOffset.UtcNow, Assess(input.Category!, description, input.People), []);
            lock (gate) Save([request, .. rows]);
            return Results.Json(request, statusCode: StatusCodes.Status201Created);
        });

        api.MapPost("/{id:guid}/review", (Guid id, ReviewInput input) =>
        {
            if (input.Action is not ("Approve" or "Override" or "Reject" or "Defer"))
                return Results.BadRequest(new { message = "Choose a valid review action." });
            var note = input.Note?.Trim() ?? "";
            if (note.Length > 500 || (input.Action is "Override" or "Reject" && note.Length == 0)
                || (input.Action == "Override" && !Priorities.Contains(input.Priority)))
                return Results.BadRequest(new { message = "Override requires a priority and reason. Reject also requires a reason. Notes can contain up to 500 characters." });

            lock (gate)
            {
                var index = rows.FindIndex(item => item.Id == id);
                if (index < 0) return Results.NotFound(new { message = "Request not found." });
                var current = rows[index];
                if (current.Reviews.LastOrDefault()?.Action is "Approve" or "Override" or "Reject")
                    return Results.Conflict(new { message = "A final review is already recorded." });
                var priority = input.Action switch
                {
                    "Approve" => current.Recommendation.Priority,
                    "Override" => input.Priority,
                    _ => null
                };
                var review = new Review(input.Action, priority, note, "Demo coordinator", DateTimeOffset.UtcNow);
                var updated = current with { Reviews = [.. current.Reviews, review] };
                var next = rows.ToList();
                next[index] = updated;
                Save(next);
                return Results.Ok(updated);
            }
        });
    }

    private static Assessment Assess(string category, string description, int people)
    {
        var rules = new (string Pattern, int Points, string Reason)[]
        {
            (@"\b(trapped|drowning|unconscious|cannot breathe|not breathing|severe bleeding|life threatening)\b",
                80, "The description mentions a potentially immediate threat to life."),
            (@"\b(rising water|building collapse|landslide|washed away|rapid flooding)\b",
                30, "The description mentions an active hazard."),
            (@"\b(no drinking water|no clean water|no food|out of medication|without shelter)\b",
                25, "The description mentions a lack of essential supplies or shelter.")
        };
        var score = category == "Rescue" ? 45 : category == "Medicine" ? 30 : 15;
        var reasons = new List<string> { $"Request type: {category}." };
        var matches = 0;
        foreach (var rule in rules)
        {
            if (!Regex.IsMatch(description, rule.Pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
                continue;
            score += rule.Points;
            reasons.Add(rule.Reason);
            matches++;
        }
        if (people >= 20)
        {
            score += people >= 100 ? 20 : 10;
            reasons.Add($"The request reports {people} affected people.");
        }
        var priority = score >= 80 ? "Critical" : score >= 45 ? "High" : score >= 25 ? "Medium" : "Low";
        var confidence = matches >= 2 ? "Strong signals" : matches == 1 ? "Some signals" : "Limited signals";
        return new Assessment(priority, Math.Min(100, score), confidence, reasons.ToArray(), "rules-v1");
    }

    internal sealed record Submission(string? Category, string? Location, string? Description, int People);
    internal sealed record ReviewInput(string? Action, string? Priority, string? Note);
    internal sealed record Assessment(string Priority, int Score, string Confidence, string[] Reasons, string Method);
    internal sealed record Review(string Action, string? Priority, string Note, string Reviewer, DateTimeOffset At);
    internal sealed record Case(Guid Id, string Category, string Location, string Description, int People,
        DateTimeOffset SubmittedAt, Assessment Recommendation, Review[] Reviews);
}
