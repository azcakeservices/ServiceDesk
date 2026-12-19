import "@angular/compiler";
import {
  Component,
  Input,
  ElementRef,
  inject,
  ChangeDetectorRef,
} from "@angular/core";
import { bootstrapApplication } from "@angular/platform-browser";
import { FormsModule } from "@angular/forms";
import {
  createElement,
  Layers,
  Inbox,
  ChartNoAxesCombined,
  Bell,
  Plus,
  Search,
  SlidersHorizontal,
  RefreshCw,
  Clock3,
  CircleCheck,
  UserRound,
  Settings,
  History,
  ArrowLeft,
  ArrowRight,
  Paperclip,
  ChevronRight,
  TriangleAlert,
  ListTodo,
  Building2,
  Menu,
  X,
  MessagesSquare,
  Mail,
  Users,
  Send,
} from "lucide";
// @ts-ignore
import template from "./desk.html";
const icons = {
  Layers,
  Inbox,
  ChartNoAxesCombined,
  Bell,
  Plus,
  Search,
  SlidersHorizontal,
  RefreshCw,
  Clock3,
  CircleCheck,
  UserRound,
  Settings,
  History,
  ArrowLeft,
  ArrowRight,
  Paperclip,
  ChevronRight,
  TriangleAlert,
  ListTodo,
  Building2,
  Menu,
  X,
  MessagesSquare,
  Mail,
  Users,
  Send,
};
@Component({ selector: "ico", template: "" })
class Icon {
  el = inject(ElementRef);
  @Input() set name(n: string) {
    this.el.nativeElement.replaceChildren(
      createElement(icons[n] || Inbox, {
        width: 18,
        height: 18,
        "stroke-width": 1.8,
      }),
    );
  }
}
@Component({ selector: "desk", imports: [FormsModule, Icon], template })
class App {
  cd = inject(ChangeDetectorRef);
  roles = {
    employee: "Əməkdaş",
    branch: "Filial müdiri",
    lead: "Qrup rəhbəri",
    agent: "İcraçı",
    department: "Şöbə inzibatçısı",
    admin: "Administrator",
    director: "Rəhbərlik",
    audit: "Auditor",
  };
  keys = Object.keys(this.roles);
  states = [
    "Yeni",
    "Təyin edilib",
    "İşdə",
    "Cavab gözləyir",
    "Həll edilib",
    "Bağlanıb",
    "Ləğv edilib",
  ];
  actions = {
    create: "Müraciət yarat",
    take: "Üzərimə götür",
    assign: "Təyin et",
    start: "İşə başla",
    ask: "Sual ver",
    reply: "Cavab yaz",
    resume: "Davam et",
    solve: "Həll et",
    return: "Geri qaytar",
    close: "Təsdiqlə və bağla",
    cancel: "Ləğv et",
    note: "Daxili qeyd",
    transfer: "Başqa qrupa ötür",
    priority: "Prioriteti dəyiş",
    config: "Parametrlər",
    profile: "İstifadəçi",
  };
  sections = {
    queue: "Müraciətlər",
    own: "Mənim müraciətlərim",
    report: "Hesabatlar",
    alerts: "Bildirişlər",
    admin: "İdarəetmə",
    audit: "Audit jurnalı",
    new: "Yeni müraciət",
    ticket: "Müraciət",
  };
  kinds = {
    people: "İstifadəçilər",
    category: "Kateqoriyalar",
    team: "Qruplar",
    branch: "Filiallar",
    sla: "SLA",
    mail: "Poçt",
  };
  user = Number(sessionStorage.getItem("profile")) || 1;
  people: any[] = [];
  d: any;
  t: any;
  history = [];
  view = "";
  menu = false;
  error = "";
  busy = false;
  filters = false;
  filter: any = {};
  page = 0;
  tab = 0;
  now = Date.now();
  f: any = {};
  files: File[] = [];
  kind = "people";
  edit: any;
  prev = "queue";
  epoch = 0;
  get me() {
    return this.person(this.user);
  }
  person(id) {
    return this.people.find((p) => p.id == id);
  }
  name(id) {
    return this.person(id)?.name || "Təyin edilməyib";
  }
  initials(id) {
    return this.name(id)
      .split(" ")
      .map((s) => s[0])
      .join("")
      .slice(0, 2);
  }
  get staff() {
    return ["agent", "lead"].includes(this.me.role);
  }
  get admin() {
    return ["admin", "department"].includes(this.me.role);
  }
  get unread() {
    return this.d.alerts.filter((n) => !n.read).length;
  }
  get headers() {
    return { "X-Demo-User": String(this.user) };
  }
  async api(path, body?: any) {
    const json = body && !(body instanceof FormData);
    const r = await fetch("/api/" + path, {
      method: body ? "POST" : "GET",
      headers: {
        ...this.headers,
        ...(json ? { "Content-Type": "application/json" } : {}),
      },
      body: json ? JSON.stringify(body) : body,
    });
    if (!r.ok)
      throw Error(
        (await r.json().catch(() => ({})))?.error ||
          {
            404: "Tapılmadı",
            403: "İcazə yoxdur",
            401: "Profil deaktivdir. Başqa profil seçin.",
          }[r.status] ||
          "Məlumatları yoxlayın · " + r.status,
      );
    if (path.startsWith("files/")) return r.blob();
    return r.json().catch(() => null);
  }
  async run(fn) {
    if (this.busy) return;
    this.busy = true;
    this.error = "";
    try {
      await fn();
    } catch (e) {
      this.error = e.message;
    } finally {
      this.busy = false;
      this.cd.markForCheck();
    }
  }
  ngOnInit() {
    this.run(async () => {
      await this.refresh();
      this.go(this.startPage());
      const id = Number(location.hash.split("/")[1]);
      if (id) await this.load(id);
    });
    setInterval(() => {
      if (!this.busy && !this.error) this.run(() => this.refresh());
    }, 60000);
  }
  startPage() {
    return (
      {
        audit: "audit",
        admin: "admin",
        department: "admin",
        director: "report",
      }[this.me.role] || "queue"
    );
  }
  async refresh() {
    this.people = await this.api("profiles");
    if (!this.me?.active) this.user = this.people.find((p) => p.active).id;
    this.d = await this.api("home");
    this.now = Date.now();
  }
  toggleProfile(picker: HTMLSelectElement) {
    if (window.innerWidth <= 980) this.menu=true;
    else if (picker.showPicker) picker.showPicker();
    else picker.focus();
  }
  switch(id) {
    if (this.busy) return;
    sessionStorage.setItem("profile", String(id));
    location.hash = "";
    location.reload();
  }
  go(view) {
    this.menu = false;
    this.view = view;
    this.error = "";
    this.t = null;
    this.history = [];
    this.reset();
    this.edit = null;
    this.files = [];
    this.f = {
      key: crypto.randomUUID(),
      cmd: "create",
      priority: 3,
      category: "",
      text: "",
    };
    window.scrollTo(0, 0);
  }
  reset() {
    this.filter = {};
    this.page = this.tab = 0;
    this.filters = false;
  }
  async load(id) {
    const { t, history } = await this.api("tickets/" + id);
    if (this.view != "ticket") this.prev = this.view;
    this.go("ticket");
    this.t = t;
    this.history = history;
    this.command(this.allowed[0]);
  }
  open(id) {
    this.run(() => this.load(id));
  }
  command(cmd) {
    this.f = { cmd, text: "", target: "" };
    this.files = [];
    this.epoch++;
  }
  get allowed() {
    const t = this.t;
    if (!t || t.state >= 5) return [];
    const a = [],
      s = t.state,
      staff = this.staff && t.team == this.me.team,
      agent = staff && t.agent == this.user;
    if (staff && s == 0) a.push("take");
    if (agent && s == 1) a.push("start");
    if (agent && s == 2) a.push("reply", "ask", "solve");
    if (agent && s == 3) a.push("resume", "reply");
    if (t.author == this.user) {
      if (s == 4) a.push("close", "return");
      else a.push("reply", "cancel");
    }
    if (staff) a.push("note");
    if (staff && this.me.role == "lead" && s < 4)
      a.push("assign", "priority", "transfer", "cancel");
    return [...new Set(a)];
  }
  get agents() {
    return this.people.filter(
      (p) =>
        p.active &&
        p.team == (this.t?.team || this.me.team) &&
        ["agent", "lead"].includes(p.role),
    );
  }
  opts(k) {
    return this.d.settings.filter((x) => x.kind == k && x.active);
  }
  save() {
    this.run(async () => {
      const a = new FormData();
      for (const [k, v] of Object.entries(this.f)) a.append(k, String(v));
      if (this.t) {
        a.append("id", this.t.id);
        a.append("version", this.t.version);
      }
      for (const file of this.files) a.append("files", file);
      const res = await this.api("tickets", a);
      await this.refresh();
      if (this.view == "new") this.view = "queue";
      await this.load(res.id).catch(() => this.go("queue"));
    });
  }
  download(file) {
    this.run(async () => {
      const a = document.createElement("a");
      a.download = file.name;
      a.href = URL.createObjectURL(await this.api("files/" + file.id));
      a.click();
      setTimeout(() => URL.revokeObjectURL(a.href), 5000);
    });
  }
  id(n) {
    return "SD-" + String(n).padStart(6, "0");
  }
  date(s) {
    return s
      ? new Date(s).toLocaleString("az-AZ", {
          timeZone: "Asia/Baku",
          day: "2-digit",
          month: "2-digit",
          hour: "2-digit",
          minute: "2-digit",
        })
      : "—";
  }
  due(t) {
    return t.state >= 4
      ? Infinity
      : Date.parse(t.answer ? t.solveBy : t.reactBy);
  }
  left(t) {
    let m = Math.ceil((this.due(t) - this.now) / 60000);
    if (!isFinite(m)) return "—";
    const n = Math.abs(m);
    return (
      (m < 0 ? "−" : "") +
      (n >= 60 ? Math.floor(n / 60) + " s " : "") +
      (n % 60) +
      " dəq"
    );
  }
  get base() {
    return this.d.tickets.filter(
      (t) => this.view != "own" || t.author == this.user,
    );
  }
  get groups() {
    let all = this.base;
    return [
      all,
      all.filter((t) => t.state < 4),
      all.filter((t) => !t.agent && t.state < 4),
      all.filter((t) => this.due(t) < this.now),
      all.filter((t) => t.agent == this.user && t.state < 4),
    ];
  }
  match(t) {
    let f = this.filter;
    return (
      (!f.from ||
        Date.parse(t.created) >= Date.parse(f.from + "T00:00:00+04:00")) &&
      (!f.to ||
        Date.parse(t.created) <= Date.parse(f.to + "T23:59:59.999+04:00"))
    );
  }
  get rows() {
    const f = this.filter;
    return this.groups[this.tab]
      .filter(
        (t) =>
          (!f.q ||
            (this.id(t.id) + " " + t.title)
              .toLocaleLowerCase("az")
              .includes(f.q.toLocaleLowerCase("az"))) &&
          ["state", "category", "priority", "agent", "branch", "team"].every(
            (k) => f[k] == null || f[k] === "" || t[k] == f[k],
          ) &&
          this.match(t),
      )
      .sort((a, b) => this.due(a) - this.due(b) || b.id - a.id);
  }
  get reports() {
    let all = this.d.metrics || this.base;
    return [
      "Ümumi",
      ...new Set(all.map((t) => t[this.filter.group || "branch"])),
    ].map((label) => {
      const a = all.filter(
          (t) => label == "Ümumi" || t[this.filter.group || "branch"] == label,
        ),
        b = a.filter((t) => this.match(t));
      const score = (key, by, flag) => {
        const c = b.filter(
          (t) =>
            t.state != 6 &&
            (t[key] || t.flags & flag || Date.parse(t[by]) < this.now),
        );
        return c.length
          ? Math.round(
              (100 *
                c.filter(
                  (t) =>
                    !(t.flags & flag) &&
                    t[key] &&
                    Date.parse(t[key]) <= Date.parse(t[by]),
                ).length) /
                c.length,
            ) + "%"
          : "—";
      };
      return [
        label,
        a.filter((t) => t.state < 4).length,
        a.filter((t) => !t.agent && t.state < 4).length,
        a.filter((t) => this.due(t) < this.now).length,
        b.length,
        b.filter((t) => t.state == 5).length,
        score("answer", "reactBy", 2),
        score("solved", "solveBy", 8),
      ];
    });
  }
  post(path, v = {}) {
    this.run(async () => {
      await this.api(path, v);
      this.edit = null;
      await this.refresh();
    });
  }
  get records() {
    return this.kind == "people"
      ? this.people.filter(
          (x) =>
            this.me.role == "admin" ||
            (x.team == this.me.team && ["agent", "employee"].includes(x.role)),
        )
      : this.d.settings.filter(
          (x) =>
            x.kind == this.kind &&
            (this.me.role == "admin" || x.value == this.me.team),
        );
  }
  change(row?) {
    this.edit = row
      ? { ...row }
      : {
          id: 0,
          name: "",
          kind: this.kind,
          value: this.me.team,
          extra: "",
          role: "employee",
          branch: this.me.branch,
          team: this.me.team,
          active: true,
        };
  }
}
bootstrapApplication(App);
