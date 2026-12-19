using System.Net.Mail;

public class Worker(IServiceScopeFactory scopes, IConfiguration config, ILogger<Worker> log)
    : BackgroundService
{
    public static void Check(Desk db, Ticket t, DateTime now)
    {
        if (t.State >= 4)
            return;
        void CheckOne(DateTime due, bool done, int bit, string name)
        {
            if (done)
                return;
            var late = now > due;
            if (now < t.Created + (due - t.Created) * 0.8)
                return;
            int mask = late ? bit * 2 : bit;
            if ((t.Flags & mask) != 0)
                return;
            t.Flags |= late ? bit * 3 : bit;
            string title = "SLA · " + name + (late ? " gecikib" : " 80%");
            if (!late && t.Agent != 0)
                db.Notify(t.Agent, t.Id, title);
            else
                foreach (
                    var id in db
                        .People.Where(p => p.Team == t.Team && p.Role == "lead" && p.Active)
                        .Select(x => x.Id)
                        .ToList()
                )
                    db.Notify(id, t.Id, title);
        }
        CheckOne(t.ReactBy, t.Answer != null, 1, "İlk cavab");
        CheckOne(t.SolveBy, t.Solved != null, 4, "Həll");
    }

    protected override async Task ExecuteAsync(CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            try
            {
                using var scope = scopes.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<Desk>();
                var now = DateTime.UtcNow;
                foreach (var t in db.Tickets.Where(t => t.State < 4).ToList())
                {
                    var old = t.Flags;
                    Check(db, t, now);
                    if (t.Flags != old)
                        t.Version++;
                }
                db.SaveChanges();
                foreach (
                    var n in db
                        .Notices.Where(x => x.Status == "pending" && x.Next <= now)
                        .OrderBy(x => x.Id)
                        .Take(100)
                        .ToList()
                )
                {
                    try
                    {
                        if (config["SmtpHost"] is string host)
                        {
                            using var client = new SmtpClient(
                                host,
                                config.GetValue("SmtpPort", 1025)
                            );
                            using var message = new MailMessage(
                                "desk@example.test",
                                $"user{n.Recipient}@example.test",
                                $"SD-{n.Ticket:D6} · {n.Title}",
                                $"http://localhost:5080/#ticket/{n.Ticket}"
                            );
                            await client.SendMailAsync(message, token);
                            n.Status = "sent";
                        }
                        else
                            n.Status = "demo";
                    }
                    catch (SmtpException)
                    {
                        if (n.Attempts >= 3)
                            n.Status = "failed";
                        else
                            n.Next = now.AddMinutes(new[] { 1, 5, 15 }[n.Attempts++]);
                    }
                    db.SaveChanges();
                }
            }
            catch (Exception ex)
            {
                log.LogWarning(ex, "Worker cycle failed");
            }
            await Task.Delay(TimeSpan.FromMinutes(1), token);
        }
    }
}
