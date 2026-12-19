using Microsoft.EntityFrameworkCore;

public static class Workflow
{
    public static async Task<IResult> Save(Desk db, HttpRequest r)
    {
        var u = db.User(r);
        if (u == null)
            return Results.Unauthorized();
        var form = await r.ReadFormAsync();
        string Get(string k) => form[k].ToString().Trim();
        int Num(string k) => int.TryParse(Get(k), out var v) ? v : -1;
        var cmd = Get("cmd");
        var msg = Get("text");
        var target = Num("target");
        IResult Error(string message = "Məlumatları yoxlayın") =>
            Results.BadRequest(new { error = message });
        var entry = new Entry
        {
            Action = cmd,
            Text = msg,
            Actor = u.Id,
        };
        if (msg.Length > 5000 || form.Files.Count > 5)
            return Error();
        foreach (var file in form.Files)
        {
            if (file.Length is < 5 or > 10485760)
                return Error("Fayl 10 MB-dan böyükdür və ya boşdur.");
            using var stream = new MemoryStream();
            await file.CopyToAsync(stream);
            var data = stream.ToArray();
            bool valid = Path.GetExtension(file.FileName).ToLowerInvariant() switch
            {
                ".png" => data.AsSpan().StartsWith(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }),
                ".jpg" or ".jpeg" => data.AsSpan().StartsWith(new byte[] { 255, 216, 255 }),
                ".pdf" => data.AsSpan().StartsWith("%PDF-"u8),
                _ => false,
            };
            if (!valid)
                return Error("Yalnız JPG, PNG və PDF qəbul edilir.");
            entry.Files.Add(new() { Name = Path.GetFileName(file.FileName), Data = data });
        }
        using var tx = db.Database.BeginTransaction();
        Ticket t;
        var now = DateTime.UtcNow;
        if (cmd == "create")
        {
            var key = Get("key");
            var title = Get("title");
            var category = Get("category");
            var priority = Num("priority");
            if (
                !Guid.TryParse(key, out _)
                || title.Length is < 5 or > 150
                || msg.Length < 10
                || priority is < 1 or > 4
            )
                return Error();
            if (db.Tickets.FirstOrDefault(x => x.Key == key && x.Author == u.Id) is { } old)
                return Results.Ok(new { id = old.Id });
            var route = db.Settings.FirstOrDefault(x =>
                x.Active && x.Kind == "category" && x.Name == category
            );
            if (route == null)
                return Error();
            var team =
                u.Branch != ""
                && db.Settings.Any(x => x.Kind == "team" && x.Active && x.Name == route.Value)
                    ? route.Value
                    : "IT";
            t = new()
            {
                Author = u.Id,
                Branch = u.Branch,
                Team = team,
                Category = category,
                Title = title,
                Body = msg,
                Key = key,
                Priority = priority,
                Policy = db.Policy(),
            };
            t.SetLimits();
            db.Tickets.Add(t);
            db.SaveChanges();
            entry.Text = "";
            db.Notify(u.Id, t.Id, "Qeydiyyata alındı");
        }
        else
        {
            if (db.Tickets.Find(Num("id")) is not { } found || !u.See(found))
                return Results.NotFound();
            t = found;
            if (t.Version != Num("version"))
                return Results.Conflict(new { error = "Müraciət dəyişib. Yeniləyin." });
            bool owner = u.Id == t.Author,
                staff = u.Staff(t.Team),
                lead = staff && u.Role == "lead",
                agent = staff && u.Id == t.Agent,
                active = t.State < 4;
            if (t.State >= 5)
                return Error();
            if (
                msg == ""
                && cmd
                    is "ask"
                        or "resume"
                        or "solve"
                        or "cancel"
                        or "return"
                        or "reply"
                        or "note"
                        or "transfer"
                        or "priority"
            )
                return Error("Şərh tələb olunur.");
            var before = $"{t.Team} · P{t.Priority} · #{t.Agent}";
            Worker.Check(db, t, now);
            switch (cmd)
            {
                case "take" when staff && t.State == 0:
                    t.Agent = u.Id;
                    t.State = 1;
                    break;
                case "assign"
                    when lead
                        && active
                        && db.People.Find(target) is { Active: true } a
                        && a.Staff(t.Team):
                    if (t.Agent != 0 && msg == "")
                        return Error("Səbəb tələb olunur.");
                    t.Agent = target;
                    t.State = 1;
                    break;
                case "transfer" when lead && active:
                    if (
                        db.Settings.Find(target) is not { Active: true, Kind: "team" } team
                        || team.Name == t.Team
                    )
                        return Error();
                    t.Team = team.Name;
                    t.Agent = 0;
                    t.State = 0;
                    break;
                case "priority" when lead && active && target is >= 1 and <= 4:
                    t.Priority = target;
                    t.SetLimits();
                    break;
                case "start" when agent && t.State == 1:
                    t.State = 2;
                    break;
                case "note" when staff:
                    break;
                case "reply" when owner || agent:
                    if (owner && t.State == 3)
                        t.State = 2;
                    break;
                case "ask" when agent && t.State == 2:
                    t.State = 3;
                    break;
                case "resume" when agent && t.State == 3:
                    t.State = 2;
                    break;
                case "solve" when agent && t.State == 2:
                    t.Solved = now;
                    t.State = 4;
                    break;
                case "return" when owner && t.State == 4:
                    t.Solved = null;
                    t.State = 2;
                    break;
                case "close" when owner && t.State == 4:
                    t.State = 5;
                    break;
                case "cancel" when (lead || owner) && active:
                    t.State = 6;
                    break;
                default:
                    return Results.StatusCode(403);
            }
            if (agent && cmd is "ask" or "reply" or "solve")
                t.Answer ??= now;
            if (cmd is "assign" or "take" or "priority" or "transfer")
                entry.Change = before + " → " + $"{t.Team} · P{t.Priority} · #{t.Agent}";
            t.Version++;
            Worker.Check(db, t, now);
        }
        entry.Ticket = t.Id;
        db.Entries.Add(entry);
        if (cmd != "note")
        {
            var title = cmd switch
            {
                "create" => "Yeni müraciət",
                "solve" => "Həll təqdim edildi",
                "return" => "Yenidən açıldı",
                "reply" or "ask" => "Yeni cavab",
                "assign" => "Təyinat",
                _ => "Status yeniləndi",
            };
            if (u.Id != t.Author)
                db.Notify(t.Author, t.Id, title);
            if (t.Agent != 0 && t.Agent != u.Id)
                db.Notify(t.Agent, t.Id, title);
            if (t.Agent == 0)
                foreach (
                    var id in db
                        .People.Where(x =>
                            x.Active && x.Team == t.Team && (x.Role == "agent" || x.Role == "lead")
                        )
                        .Select(x => x.Id)
                        .ToList()
                )
                    db.Notify(id, t.Id, title);
        }
        db.SaveChanges();
        tx.Commit();
        return Results.Ok(new { id = t.Id });
    }
}
