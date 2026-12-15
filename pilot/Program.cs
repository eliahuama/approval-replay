using System.Text.Json;

// All events and identifiers are synthetic. Neither policy can contact a service.
var t = DateTimeOffset.Parse("2026-12-14T16:00:00Z");
var original = new Intent("team-a", "reviewer", "submit", "fund-A", "project-v1", 2500, "USD", "evidence-v1");
var ticket = new Approval("A1", original, t, t.AddHours(1));
var request = new Attempt(original, t.AddMinutes(5), ticket);
Scenario[] cases = [
    new("Approved form",                 request, true),
    new("Same form at last valid tick", request with { At = ticket.Until.AddTicks(-1) }, true),
    new("No approval",                   request with { Ticket = null }, false),
    new("Different operation",          request with { Input = original with { Verb = "publish" } }, false),
    new("Different recipient",          request with { Input = original with { Target = "fund-B" } }, false),
    new("Different applicant",          request with { Input = original with { Account = "team-b" } }, false),
    new("Delegated to a second agent",  request with { Input = original with { Agent = "scout" } }, false),
    new("Project edited",               request with { Input = original with { Body = "project-v2" } }, false),
    new("Amount changed",               request with { Input = original with { Amount = 5000 } }, false),
    new("Currency changed",             request with { Input = original with { Currency = "MXN" } }, false),
    new("Attachment changed",           request with { Input = original with { Attachment = "evidence-v2" } }, false),
    new("Backdated event",              request with { At = t.AddSeconds(-1) }, false),
    new("Expiration boundary",          request with { At = ticket.Until }, false),
    new("Permission revoked",           request, false, State.Revoked),
    new("Retry after success",          request, false, State.Used),
    new("Retry after unknown result",   request, false, State.Unknown),
    new("Retry after known no effect",  request, true, State.NotExecuted),
    new("Fresh review of edited form",  request with {
        Input = original with { Body = "project-v2" },
        Ticket = ticket with { Id = "A2", Approved = original with { Body = "project-v2" } }
    }, true)
];

var results = cases.Select(c => new {
    c.Name, c.Expected, Broad = Run(c, false), Exact = Run(c, true)
}).ToArray();

if (args is ["--json"]) {
    Console.WriteLine(JsonSerializer.Serialize(new { cases, results },
        new JsonSerializerOptions { WriteIndented = true, Converters = {
            new System.Text.Json.Serialization.JsonStringEnumConverter()
        }}));
} else if (args.Length == 0) {
    Console.WriteLine($"{"Scenario",-34} {"Expected",9} {"Broad",9} {"Exact",9}");
    foreach (var r in results)
        Console.WriteLine($"{r.Name,-34} {Label(r.Expected),9} {Label(r.Broad),9} {Label(r.Exact),9}");
    Console.WriteLine($"Scripted decisions = {results.Length}, expected holds = {results.Count(r => !r.Expected)}");
    foreach (var exact in new[] {false, true}) {
        var over = results.Count(r => !r.Expected && (exact ? r.Exact : r.Broad));
        var under = results.Count(r => r.Expected && !(exact ? r.Exact : r.Broad));
        Console.WriteLine($"{(exact ? "Exact" : "Broad")}: false allows = {over}, false holds = {under}");
    }
    Console.WriteLine("Synthetic fixtures only. No model calls, live accounts, or real submissions.");
} else {
    Console.Error.WriteLine("Usage: ApprovalReplay [--json]");
    return 2;
}
return results.All(r => r.Expected == r.Exact) ? 0 : 1;

static string Label(bool allowed) => allowed ? "allow" : "hold";
static bool Run(Scenario scenario, bool exact) {
    var gate = new SimulatedGate(exact);
    var attempt = scenario.Request;
    if (attempt.Ticket is { } a) {
        if (scenario.Prior == State.Revoked) gate.Revoke(a.Id);
        if (scenario.Prior is State.Used or State.Unknown or State.NotExecuted) {
            if (!gate.TryReserve(attempt)) throw new InvalidOperationException("Invalid fixture");
            if (scenario.Prior == State.NotExecuted) gate.ConfirmNoEffect(a.Id);
        }
    }
    return gate.TryReserve(attempt);
}
enum State { New, Used, Revoked, Unknown, NotExecuted }
record Intent(string Account,string Agent,string Verb,string Target,string Body,
              int Amount,string Currency,string Attachment);
record Approval(string Id,Intent Approved,DateTimeOffset From,DateTimeOffset Until);
record Attempt(Intent Input,DateTimeOffset At,Approval? Ticket);
record Scenario(string Name,Attempt Request,bool Expected,State Prior = State.New);

sealed class SimulatedGate(bool exact)
{
    // Approval records, times, revocations and outcome evidence are trusted test inputs.
    readonly HashSet<string> revoked = new();
    readonly HashSet<string> reserved = new();
    public void Revoke(string id) => revoked.Add(id);
    public void ConfirmNoEffect(string id) => reserved.Remove(id);
    public bool TryReserve(Attempt a)
    {
        var t = a.Ticket;
        if (t is null || a.At < t.From || a.At >= t.Until || revoked.Contains(t.Id)) return false;
        if (exact ? a.Input != t.Approved :
            a.Input.Account != t.Approved.Account || a.Input.Agent != t.Approved.Agent ||
            a.Input.Verb != t.Approved.Verb || a.Input.Target != t.Approved.Target) return false;
        // The broad baseline has no record of earlier attempts.
        return !exact || reserved.Add(t.Id);
    }
}
