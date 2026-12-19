using System.Net;
using Microsoft.EntityFrameworkCore;

var b = WebApplication.CreateBuilder(args);
b.WebHost.ConfigureKestrel(k => k.Limits.MaxRequestBodySize = 55_000_000);
b.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new UtcConverter()));
b.Services.AddOpenApi();
b.Services.AddDbContext<Desk>(o =>
{
    if (b.Configuration["DeskPostgres"] is string pg)
        o.UseNpgsql(pg);
    else
        o.UseSqlite("Data Source=desk.db");
});
b.Services.AddHostedService<Worker>();
var app = b.Build();
using (var scope = app.Services.CreateScope())
    scope.ServiceProvider.GetRequiredService<Desk>().Seed();
app.Use(
    async (c, next) =>
    {
        if (
            c.Connection.RemoteIpAddress is not { } ip
            || !IPAddress.IsLoopback(ip)
            || c.Request.Host.Host is not ("localhost" or "127.0.0.1" or "[::1]")
        )
        {
            c.Response.StatusCode = 403;
            return;
        }
        c.Response.Headers.CacheControl = "no-store";
        c.Response.Headers["X-Content-Type-Options"] = "nosniff";
        try
        {
            await next();
        }
        catch (DbUpdateException)
        {
            c.Response.StatusCode = 409;
            await c.Response.WriteAsJsonAsync(
                new { error = "Məlumat dəyişib və ya təkrarlanır. Yeniləyin." }
            );
        }
    }
);
app.UseDefaultFiles();
app.UseStaticFiles();
app.MapOpenApi();
var api = app.MapGroup("/api");
api.MapGet("/profiles", (Desk db) => db.People.OrderBy(x => x.Id).ToArray());
api.MapGet("/home", (Desk db, HttpRequest r) =>
{
    var u = db.User(r);
    if (u == null)
        return Results.Unauthorized();
    var q = db.Tickets.AsNoTracking();
    var team = u.Staff(u.Team);
    var all = q.Where(t =>
        t.Author == u.Id || team && t.Team == u.Team || u.Role == "branch" && t.Branch == u.Branch
    );
    var tickets = all.Select(t => new
        {
            t.Id,
            t.Title,
            t.Team,
            t.Author,
            t.Agent,
            t.Branch,
            t.Category,
            t.State,
            t.Created,
            t.Priority,
            t.Answer,
            t.Solved,
            t.ReactBy,
            t.SolveBy,
            t.Flags,
        })
        .ToList();
    var metrics =
        u.Role == "director"
            ? q.Select(t => new
                {
                    t.Team,
                    t.Branch,
                    t.State,
                    t.Created,
                    t.Agent,
                    t.Answer,
                    t.Solved,
                    t.ReactBy,
                    t.SolveBy,
                    t.Flags,
                })
                .ToList()
            : null;
    var logs =
        u.Role == "audit"
            ? db
                .Entries.Where(x => x.Action != "note")
                .OrderByDescending(x => x.Id)
                .Select(x => new
                {
                    x.At,
                    x.Ticket,
                    x.Action,
                    x.Actor,
                    x.Change,
                })
                .Take(300)
                .ToList()
            : null;
    var mail =
        u.Role == "admin" ? db.Notices.OrderByDescending(x => x.Id).Take(100).ToList() : null;
    return Results.Ok(
        new
        {
            tickets,
            metrics,
            logs,
            mail,
            settings = db.Settings.OrderBy(x => x.Id).ToList(),
            alerts = db
                .Notices.Where(x => x.Recipient == u.Id)
                .OrderByDescending(x => x.Id)
                .ToArray(),
        }
    );
});
api.MapGet("/tickets/{id:int}", (int id, Desk db, HttpRequest r) =>
{
    var t = db.Tickets.Find(id);
    var u = db.User(r);
    if (t == null || u?.See(t) != true)
        return Results.NotFound();
    var staff = u.Staff(t.Team);
    var history = db
        .Entries.Where(e => e.Ticket == id && (staff || e.Action != "note"))
        .OrderBy(e => e.Id)
        .Select(e => new
        {
            e.Id,
            e.Actor,
            e.Action,
            e.Text,
            e.Change,
            e.At,
            files = e.Files.Select(f => new { f.Id, f.Name }),
        })
        .ToList();
    return Results.Ok(new { t, history });
});
api.MapGet("/files/{id:int}", (int id, Desk db, HttpRequest r) =>
{
    var u = db.User(r);
    var e = db.Entries.FirstOrDefault(e => e.Files.Any(f => f.Id == id));
    if (
        e == null
        || db.Tickets.Find(e.Ticket) is not { } t
        || u?.See(t) != true
        || e.Action == "note" && !u.Staff(t.Team)
    )
        return Results.NotFound();
    var f = db.Files.Find(id)!;
    return Results.File(f.Data, "application/octet-stream", f.Name);
});
api.MapPost("/tickets", Workflow.Save);
api.MapPost("/read/{id:int}", (int id, Desk db, HttpRequest r) =>
{
    if (db.User(r) is not { } u)
        return Results.Unauthorized();
    db.Notices.Where(x => x.Recipient == u.Id && (id == 0 || x.Id == id))
        .ExecuteUpdate(x => x.SetProperty(y => y.Read, true));
    return Results.Ok();
});
Admin.Map(api);
app.Run();

class UtcConverter : System.Text.Json.Serialization.JsonConverter<DateTime>
{
    public override DateTime Read(
        ref System.Text.Json.Utf8JsonReader reader,
        Type type,
        System.Text.Json.JsonSerializerOptions options
    ) => reader.GetDateTime().ToUniversalTime();

    public override void Write(
        System.Text.Json.Utf8JsonWriter writer,
        DateTime value,
        System.Text.Json.JsonSerializerOptions options
    ) => writer.WriteStringValue(DateTime.SpecifyKind(value, DateTimeKind.Utc));
}
