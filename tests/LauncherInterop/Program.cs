using Kl.Core;
using Newtonsoft.Json.Linq;
using Design = Ked.ProjectUI.DialogueDesign;

// 실제 양쪽 TCP 구현과 판독기를 연결한다. 화면 그리기 완료 신호와 장면만 시험 자료로 대체한다.
var root = AppContext.BaseDirectory;
var spec = DialogueData.Descriptor(root, true);
string Fixture(string name) => Path.Combine(root, "GE03", name);
void Require(bool ok, string step)
{
    if (!ok) throw new InvalidDataException(step);
}
string NewId() => Guid.NewGuid().ToString("N");
var binding = new TemplateBinding(NewId(), "ked-template-classic", "0.7.2", new string('a', 64), 1, 1);
var info = JObject.FromObject(new {
    format = "ked-project/2", projectId = binding.ProjectId, name = "모래 시장",
    template = new { id = binding.TemplateId, version = binding.Version, fingerprint = binding.Fingerprint,
        contentVersion = binding.ContentVersion, saveVersion = binding.SaveVersion }
});
File.WriteAllText(Path.Combine(root, "ked-project.json"), info.ToString());
int received = 0;
const string line = "line:db01_005";
var request = new ReadingRequest(NewId(), line, null, binding, Intent: "previewLine", Replace: true,
    OnDialogue: _ => Interlocked.Increment(ref received));
using var channel = new ReadingChannel(root, request);
channel.Attach(new TestProcess());
var launch = TemplateLaunch.Resolve(new[] { "--project", root, "--ked-launch", "previewLine", "--preview-line", line },
    "ked-template-classic", "0.7.2", new[] { "studioHome", "distributionHome", "previewLine", "display", "replaceText" });
Environment.SetEnvironmentVariable("KED_STUDIO_READING", channel.Ticket);
using var player = StudioConnection.Open(launch) ?? throw new InvalidDataException("StudioConnection");
var display = player.Display;
var scene = JObject.Parse(File.ReadAllText(Fixture("scene.json")));
var samples = new JArray();
DisplayReport Send(Design input, bool rendered, JObject frame)
{
    var design = input.Feedback(rendered);
    display.Report(frame, design);
    var before = Volatile.Read(ref received);
    player.Tick(_ => false);
    Require(SpinWait.SpinUntil(() => Volatile.Read(ref received) > before || player.Closed, 3000), "ReadingChannel timeout");
    Require(!player.Closed, "Launcher ReadingChannel rejected L08 display (version, projectId, request, pid).");
    var report = channel.Read().Report;
    Require(report?.Design?.Digest == input.Digest && report.Design.State == (string)design["state"] &&
        report.Design.Property == input.Property && report.Design.Reason == input.Reason, "feedback");
    Require(report.Edit == 0 && report.Revision == display.Revision, "revision/edit");
    samples.Add(new JObject { ["revision"] = report.Revision, ["edit"] = report.Edit, ["mode"] = report.Mode,
        ["design"] = design, ["scene"] = ((JObject)display.Snapshot())["scene"] });
    return report;
}

Require(Send(Design.Read(Fixture("inherit")), false, null).Mode == "idle", "idle");
display.Observe(new object(), line, "previewLine", true);
long revision = display.Revision;
foreach (var name in new[] {"inherit", "all", "reset-size", "reject"})
{
    var folder = Fixture(name);
    var playerValue = Design.Read(folder);
    var expected = JObject.Parse(File.ReadAllText(Path.Combine(folder, "design.json")));
    Require(JToken.DeepEquals(playerValue.Feedback(true), expected), name);
    DialogueData launcher = null;
    try { launcher = DialogueData.Read(folder, spec); }
    catch (InvalidDataException) when (name == "reject") { }
    Require((launcher != null) == playerValue.Valid, "validity " + name);
    if (launcher != null)
    {
        Require(launcher.Revision == playerValue.Digest && launcher.Values.Size == playerValue.Size &&
            launcher.Values.Bottom == playerValue.Bottom && (launcher.Values.Image != null) == (playerValue.Image != null), name);
        Send(playerValue, false, scene);
    }
    var result = Send(playerValue, true, scene);
    Require(result.Scene?.Sequence == 1 && result.Scene.Slots.Single().Sprite == "a/02" &&
        result.Scene.Stats["호감"] == 3 && result.Scene.Conditions["편지"] && !result.Scene.Conditions["재회"], "scene");
    Console.WriteLine($"PASS {name} {result.Design.State} {result.Design.Property} {result.Design.Reason}");
}
var all = Design.Read(Fixture("all"));
scene["camera"]["x"] = 25;
var moved = Send(all, true, scene);
Require(moved.Scene?.Sequence == 2 && moved.Scene.Camera.X == 25 && moved.Revision == revision, "camera");
for (int i = 0; i < 100; i++) scene["conditions"][new string('x', 50) + i] = true;
var large = Send(all, true, scene);
Require(large.Scene?.Sequence == 3 && large.Scene.Conditions.Count == 102 && large.Revision == revision, "large");
Console.WriteLine($"PASS TCP {received} reports, unchanged line revision {revision}, sequence 1..3, >4096 bytes");
if (args.Length == 1) File.WriteAllText(args[0], samples.ToString());
sealed class TestProcess : IStartedProcess
{
    public bool HasExited => false;
    public int Id => Environment.ProcessId;
}

// 초상 미리보기는 이 시험의 범위 밖이다.
static class PortraitResolver
{
    public static string NormalizeEmotionCode(string _) => throw new NotSupportedException();
}
