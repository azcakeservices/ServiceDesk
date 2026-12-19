using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;

public class Desk(DbContextOptions<Desk> options) : DbContext(options)
{
    public DbSet<Person> People => Set<Person>();
    public DbSet<Setting> Settings => Set<Setting>();
    public DbSet<Ticket> Tickets => Set<Ticket>();
    public DbSet<Entry> Entries => Set<Entry>();
    public DbSet<Upload> Files => Set<Upload>();
    public DbSet<Notice> Notices => Set<Notice>();

    public Person? User(HttpRequest r) =>
        People.Find(int.TryParse(r.Headers["X-Demo-User"], out int id) ? id : 0)
            is { Active: true } p
            ? p
            : null;

    public void Notify(int who, int ticket, string title)
    {
        if (who > 0)
            Notices.Add(
                new()
                {
                    Recipient = who,
                    Ticket = ticket,
                    Title = title,
                }
            );
    }

    public void Seed()
    {
        Database.EnsureCreated();
        if (People.Any())
            return;
        using var seedTransaction = Database.BeginTransaction();
        int i = 0;
        foreach (
            var row in new[]
            {
                "Elnur Məmmədli|lead",
                "Leyla Həsənova|employee",
                "Rauf Əliyev|agent",
                "Nigar Səlimova|agent",
                "Aysel Quliyeva|employee",
                "Kamran Əliyev|branch",
                "Tural İsmayılov|admin",
                "Nərmin Abbasova|audit",
                "Orxan Vəliyev|director",
                "Fidan Qasımova|lead",
                "Murad Rzayev|agent",
                "Sevinc Hüseynli|department",
            }
        )
        {
            var a = row.Split('|');
            i++;
            People.Add(
                new()
                {
                    Name = a[0],
                    Role = a[1],
                    Branch = i == 5 ? "Nizami" : "Yasamal",
                    Team = i is 10 or 11 ? "Texniki xidmət" : "IT",
                }
            );
            SaveChanges();
        }
        foreach (
            var row in new[]
            {
                "team|IT",
                "team|Texniki xidmət",
                "branch|Yasamal",
                "branch|Nizami",
                "category|Kassa / Printer|IT",
                "category|Şəbəkə / İnternet|IT",
                "category|Proqram / Giriş|IT",
                "category|Avadanlıq / Soyuducu|Texniki xidmət",
                "category|Digər|",
                "sla|P1|5|60",
                "sla|P2|15|240",
                "sla|P3|60|480",
                "sla|P4|240|1440",
            }
        )
        {
            var a = row.Split('|');
            Settings.Add(
                new()
                {
                    Kind = a[0],
                    Name = a[1],
                    Value = a.ElementAtOrDefault(2) ?? "",
                    Extra = a.ElementAtOrDefault(3) ?? "",
                }
            );
        }
        SaveChanges();
        string[] titles =
        [
            "Kassa printeri çek çap etmir",
            "Wi-Fi şəbəkəsi tez-tez kəsilir",
            "Satış hesabatına giriş alınmır",
            "İkinci kassada kağız ilişir",
            "POS terminal şəbəkəyə qoşulmur",
            "Yeni əməkdaş üçün giriş tələb olunur",
            "Anbar printerinin sazlanması",
            "İnternet sürəti aşağıdır",
            "Hesabatda filial görünmür",
            "Çekdə tarix səhv göstərilir",
            "Router yenidən başladılmalıdır",
            "Sifariş ekranı açılmır",
            "Soyuducunun temperaturu yüksəlib",
        ];
        int[] states = [2, 0, 3, 1, 2, 0, 4, 2, 5, 6, 0, 4, 0],
            priorities = [1, 2, 3, 2, 3, 4, 3, 2, 4, 4, 3, 3, 2];
        var policies = Policy();
        for (i = 0; i < titles.Length; i++)
        {
            var state = states[i];
            var author = i % 3 == 1 ? 5 : 2;
            var start = DateTime.UtcNow.AddMinutes(
                -new[] { 38, 19, 78, 6, 14, 24, 90, 45, 150, 140, 8, 75, 22 }[i]
            );
            var t = new Ticket
            {
                Title = titles[i],
                Body = titles[i] + ". Zəhmət olmasa, filialla əlaqə saxlayıb kömək edin.",
                Author = author,
                Branch = People.Find(author)!.Branch,
                Category = Settings
                    .Where(x => x.Kind == "category")
                    .OrderBy(x => x.Id)
                    .ToList()[i == 12 ? 3 : i % 3]
                    .Name,
                Team = i == 12 ? "Texniki xidmət" : "IT",
                Priority = priorities[i],
                State = state,
                Agent = state is 0 or 6 ? 0 : i % 2 + 3,
                Created = start,
                Policy = policies,
            };
            if (state is >= 2 and <= 5)
                t.Answer = start.AddMinutes(3);
            if (state is 4 or 5)
                t.Solved = start.AddMinutes(45);
            t.SetLimits();
            Tickets.Add(t);
            SaveChanges();
            Entries.Add(
                new()
                {
                    Ticket = t.Id,
                    Actor = author,
                    Action = "create",
                    At = start,
                }
            );
            if (t.Answer != null)
                Entries.Add(
                    new()
                    {
                        Ticket = t.Id,
                        Actor = t.Agent,
                        Action = state == 3 ? "ask" : "reply",
                        Text =
                            state == 3
                                ? "Xəta mesajını göndərə bilərsiniz?"
                                : "Sorğunu yoxlayırıq.",
                        At = t.Answer.Value,
                    }
                );
            if (t.Solved != null)
                Entries.Add(
                    new()
                    {
                        Ticket = t.Id,
                        Actor = t.Agent,
                        Action = "solve",
                        Text = "Sazlamalar yeniləndi. Yoxlayın.",
                        At = t.Solved.Value,
                    }
                );
        }
        Notify(1, 2, "Yeni müraciət");
        SaveChanges();
        seedTransaction.Commit();
    }

    public string Policy() =>
        string.Join(
            ';',
            Settings
                .Where(x => x.Kind == "sla")
                .OrderBy(x => x.Name)
                .Select(x => x.Value + "," + x.Extra)
        );
}

public class Person
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Role { get; set; } = "";
    public string Team { get; set; } = "";
    public string Branch { get; set; } = "";
    public bool Active { get; set; } = true;

    public bool Staff(string team) => Team == team && Role is "lead" or "agent";

    public bool See(Ticket t) =>
        Id == t.Author || Staff(t.Team) || Role == "branch" && Branch == t.Branch;
}

[Index(nameof(Kind), nameof(Name), IsUnique = true)]
public class Setting
{
    public int Id { get; set; }
    public string Kind { get; set; } = "";
    public string Name { get; set; } = "";
    public string Value { get; set; } = "";
    public string Extra { get; set; } = "";
    public bool Active { get; set; } = true;
}

[Index(nameof(Author), nameof(Key), IsUnique = true)]
[Index(nameof(Team), nameof(State))]
public class Ticket
{
    public int Id { get; set; }
    public string Key { get; set; } = Guid.NewGuid().ToString();
    public string Title { get; set; } = "";
    public string Body { get; set; } = "";
    public string Category { get; set; } = "";
    public string Branch { get; set; } = "";
    public string Team { get; set; } = "";
    public string Policy { get; set; } = "";
    public int Author { get; set; }
    public int Agent { get; set; }
    public int State { get; set; }
    public int Priority { get; set; }
    public int Flags { get; set; }

    [ConcurrencyCheck]
    public int Version { get; set; }
    public DateTime Created { get; set; } = DateTime.UtcNow;
    public DateTime ReactBy { get; set; }
    public DateTime SolveBy { get; set; }
    public DateTime? Answer { get; set; }
    public DateTime? Solved { get; set; }

    public void SetLimits()
    {
        var a = Policy.Split(';')[Priority - 1].Split(',');
        if (Answer == null)
            ReactBy = Created.AddMinutes(int.Parse(a[0]));
        SolveBy = Created.AddMinutes(int.Parse(a[1]));
    }
}

public class Entry
{
    public int Id { get; set; }
    public int Ticket { get; set; }
    public int Actor { get; set; }
    public DateTime At { get; set; } = DateTime.UtcNow;
    public string Action { get; set; } = "";
    public string Text { get; set; } = "";
    public string Change { get; set; } = "";
    public List<Upload> Files { get; set; } = [];
}

public class Upload
{
    public int Id { get; set; }
    public int EntryId { get; set; }
    public string Name { get; set; } = "";

    [JsonIgnore]
    public byte[] Data { get; set; } = [];
}

public class Notice
{
    public int Id { get; set; }
    public int Recipient { get; set; }
    public int Ticket { get; set; }
    public int Attempts { get; set; }
    public bool Read { get; set; }
    public string Title { get; set; } = "";
    public string Status { get; set; } = "pending";
    public DateTime Next { get; set; } = DateTime.UtcNow;
}
