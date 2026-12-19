public static class Admin
{
    public static void Map(RouteGroupBuilder api)
    {
        api.MapPost("/settings", (Setting s, Desk db, HttpRequest r) =>
        {
            var u = db.User(r);
            if (u == null)
                return Results.Unauthorized();
            if (
                u.Role != "admin"
                && !(u.Role == "department" && s.Kind == "category" && s.Value == u.Team)
            )
                return Results.StatusCode(403);
            if (
                s.Kind is not ("category" or "branch" or "team" or "sla")
                || string.IsNullOrWhiteSpace(s.Name)
                || s.Name.Length > 100
            )
                return Results.BadRequest();
            var old = db.Settings.Find(s.Id);
            if (
                old != null
                && (
                    old.Kind != s.Kind
                    || old.Name != s.Name
                    || u.Role == "department" && old.Value != u.Team
                )
            )
                return Results.BadRequest();
            if (
                s.Kind == "sla"
                && (
                    old == null
                    || !s.Active
                    || !int.TryParse(s.Value, out var a)
                    || !int.TryParse(s.Extra, out var b)
                    || a < 1
                    || b < a
                    || b > 525600
                )
            )
                return Results.BadRequest();
            if (s.Kind == "team" && s.Name == "IT" && !s.Active)
                return Results.BadRequest();
            if (
                s.Kind == "category"
                && s.Value != ""
                && !db.Settings.Any(x => x.Kind == "team" && x.Name == s.Value && x.Active)
            )
                return Results.BadRequest();
            var change = old == null ? "" : $"{old.Value} {old.Extra} {old.Active} → ";
            if (old == null)
            {
                s.Id = 0;
                db.Settings.Add(s);
            }
            else
                db.Entry(old).CurrentValues.SetValues(s);
            db.Entries.Add(
                new()
                {
                    Action = "config",
                    Actor = u.Id,
                    Change = s.Name + " · " + change + $"{s.Value} {s.Extra} {s.Active}",
                }
            );
            db.SaveChanges();
            return Results.Ok();
        });
        api.MapPost("/people", (Person p, Desk db, HttpRequest r) =>
        {
            var u = db.User(r);
            var old = db.People.Find(p.Id);
            if (
                u == null
                || p.Id == u.Id
                || u.Role != "admin"
                    && !(
                        u.Role == "department"
                        && old != null
                        && old.Team == u.Team
                        && p.Team == u.Team
                        && old.Role is "employee" or "agent"
                        && p.Role is "employee" or "agent"
                        && old.Branch == p.Branch
                        && old.Active == p.Active
                        && old.Name == p.Name
                    )
            )
                return Results.StatusCode(403);
            if (
                p.Role
                    is not (
                        "employee"
                        or "branch"
                        or "agent"
                        or "lead"
                        or "department"
                        or "admin"
                        or "director"
                        or "audit"
                    )
                || string.IsNullOrWhiteSpace(p.Name)
                || !db.Settings.Any(x => x.Active && x.Kind == "team" && x.Name == p.Team)
                || !db.Settings.Any(x => x.Active && x.Kind == "branch" && x.Name == p.Branch)
            )
                return Results.BadRequest();
            if (
                old != null
                && (!p.Active || !p.Staff(old.Team))
                && db.Tickets.Any(t => t.Agent == p.Id && t.State <= 4)
            )
                return Results.Conflict(
                    new { error = "Əvvəlcə müraciətləri başqa icraçıya ötürün." }
                );
            var change =
                $"{p.Name} · {old?.Role} {old?.Team} {old?.Active} → {p.Role} {p.Team} {p.Active}";
            if (old == null)
            {
                p.Id = 0;
                db.People.Add(p);
            }
            else
                db.Entry(old).CurrentValues.SetValues(p);
            db.Entries.Add(
                new()
                {
                    Action = "profile",
                    Actor = u.Id,
                    Change = change,
                }
            );
            db.SaveChanges();
            return Results.Ok();
        });
        api.MapPost("/mail/{id:int}", (int id, Desk db, HttpRequest r) =>
        {
            if (db.User(r) is not { Role: "admin" } u)
                return Results.StatusCode(403);
            if (id == 0)
                db.Notify(u.Id, 0, "Test");
            else if (db.Notices.Find(id) is { Status: "failed" } n)
            {
                n.Status = "pending";
                n.Attempts = 0;
                n.Next = DateTime.UtcNow;
            }
            else
                return Results.BadRequest();
            db.SaveChanges();
            return Results.Ok();
        });
    }
}
