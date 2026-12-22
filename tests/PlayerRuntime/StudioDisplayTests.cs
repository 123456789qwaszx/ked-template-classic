using System;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

public sealed class StudioDisplayTests
{
    private const string Request = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
    private const string Id = "line:db01_005";
    private static StudioDisplay Create() => new("session", "project", Request);

    private static JObject Edit(StudioDisplay display, string body = "새 문구")
    {
        var message = JObject.FromObject(display.Snapshot());
        message["edit"] = 1;
        message["text"] = body;
        return message;
    }

    [Test]
    public void 현재_표시만_한번_바꾸며_응답에는_본문을_싣지_않는다()
    {
        var display = Create();
        var line = new object();
        display.Observe(line, "story", Id, false, true);
        var packet = Edit(display);
        int count = 0;
        bool Apply(string text) { count++; return text == "새 문구"; }
        display.Apply(packet, Apply);
        display.Observe(line, "story", Id, false, true);
        display.Apply(packet, Apply);
        Assert.That(count, Is.EqualTo(1));
        var state = JObject.FromObject(display.Snapshot());
        Assert.That((string)state["result"], Is.EqualTo("applied"));
        Assert.That(state.ToString(), Does.Not.Contain("새 문구"));
    }

    [TestCase("session")]
    [TestCase("project")]
    [TestCase("request")]
    [TestCase("story")]
    [TestCase("line")]
    [TestCase("mode")]
    public void 지난_요청과_다른_대상은_무시한다(string field)
    {
        var display = Create();
        display.Observe(new object(), "story", Id, true, true);
        var packet = Edit(display);
        packet[field] = "old";
        display.Apply(packet, _ => throw new Exception());
        Assert.That((long)JObject.FromObject(display.Snapshot())["edit"], Is.Zero);
    }

    [Test]
    public void 같은_줄을_다시_만나도_옛_문구와_시각_미리보기를_쓰지_않는다()
    {
        var display = Create();
        var line = new object();
        display.Observe(line, "story", Id, false, true);
        var old = Edit(display);
        display.Begin(Guid.NewGuid().ToString("N"));
        display.Observe(line, "story", Id, true, true);
        Assert.That((string)JObject.FromObject(display.Snapshot())["mode"], Is.EqualTo("idle"));
        display.Observe(new object(), "story", Id, true, true);
        var first = Edit(display);
        display.Observe(new object(), "story", Id, true, true);
        display.Apply(first, _ => throw new Exception());
        display.Apply(old, _ => throw new Exception());
        Assert.That((long)Edit(display)["revision"], Is.GreaterThan((long)first["revision"]));
        display.Begin(null);
        display.Observe(new object(), "story", Id, false, true);
        Assert.That((string)JObject.FromObject(display.Snapshot())["mode"], Is.EqualTo("idle"));
    }

    [TestCase("<<call>>")]
    [TestCase("끝 #line:next")]
    [TestCase("두\n줄")]
    [TestCase(" ")]
    public void 구조가_바뀌는_본문을_거절한다(string text)
    {
        var display = Create();
        display.Observe(new object(), "story", Id, false, true);
        display.Apply(Edit(display, text), _ => throw new Exception());
        Assert.That((string)JObject.FromObject(display.Snapshot())["result"], Is.EqualTo("rejected"));
    }

    [Test]
    public void 표시할_수_없는_줄과_거절한_요청은_반영하지_않는다()
    {
        var display = Create();
        display.Observe(new object(), "story", Id, false, false);
        display.Apply(Edit(display), _ => throw new Exception());
        display.Reject();
        display.Observe(new object(), "story", Id, false, true);
        var state = JObject.FromObject(display.Snapshot());
        Assert.That((string)state["mode"], Is.EqualTo("error"));
        Assert.That((string)state["line"], Is.Null);
    }

    [Test]
    public void 일반_요청과_미리보기는_추가_식별자만_받는다()
    {
        Assert.That(PlayerRequestFile.TryRead("{\"story\":\"s\",\"studioRequest\":\"id\"}", out var play, out _));
        Assert.That(play.StudioRequest, Is.EqualTo("id"));
        Assert.That(PlayerRequestFile.TryRead("{\"previewLine\":\"x\",\"studioRequest\":\"p\"}", out var preview, out _));
        Assert.That(preview.StudioRequest, Is.EqualTo("p"));
        Assert.That(preview.Line, Is.Null);
        Assert.That(PlayerRequestFile.TryRead("{\"line\":\"x\"}", out var legacy, out _));
        Assert.That(legacy.StudioRequest, Is.Null);
        Assert.That(PlayerRequestFile.TryRead("{\"previewLine\":\"x\",\"trace\":true,\"atUs\":5}", out _, out _), Is.False);
    }
}
