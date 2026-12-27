using System;
using System.IO;
using Ked.Samples.UI;
using NUnit.Framework;

namespace Ked.Classic.Tests
{
    public sealed class ClassicCreditTests
    {
        [TestCase("School/Room", "SE/Bell", "school/room", "se/bell")]
        [TestCase("room.png", "audio/bell", null, null)]
        public void EndingUsesTypedKeys(string picture, string music, string expectedImage, string expectedAudio)
        {
            var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")));
            try
            {
                File.WriteAllText(Path.Combine(dir.FullName, "ending.json"),
                    Newtonsoft.Json.JsonConvert.SerializeObject(new { version = 1, picture, music, message = "끝" }));
                var ending = EndingCredits.Load(dir.FullName);
                Assert.AreEqual(expectedImage, ending.Picture);
                Assert.AreEqual(expectedAudio, ending.Music);
            }
            finally { dir.Delete(true); }
        }

        [Test]
        public void TimelineKeepsTheOpeningStillAndTheFinalMessageSeparate()
        {
            var clock = new CreditTimeline(2, 16f);
            Assert.AreEqual(-1, clock.Page);
            Assert.AreEqual(0, clock.Opacity);
            clock.Advance(2);
            Assert.AreEqual(0, clock.Page);
            Assert.AreEqual(1, clock.Opacity);
            clock.Advance(6);
            Assert.AreEqual(1, clock.Page);
            clock.Pause(true);
            clock.Advance(50);
            Assert.AreEqual(8, clock.Elapsed);
            clock.Pause(false);
            clock.Advance(7.5f);
            Assert.AreEqual(2, clock.Page);
            Assert.That(clock.Volume, Is.InRange(.3f, .4f));
            clock.Advance(50);
            Assert.IsTrue(clock.Finished);
            Assert.AreEqual(1, clock.Progress);
            Assert.AreEqual(0, clock.Volume);
        }

        [TestCase(0, 0)]
        [TestCase(1, 0)]
        [TestCase(5, 2)]
        public void MissingOrShortMusicDoesNotCutOffText(int credits, int seconds)
        {
            var clock = new CreditTimeline(credits, seconds);
            Assert.That(clock.Duration, Is.GreaterThanOrEqualTo(CreditTimeline.Intro + (credits + 1) * 4));
            for (int i = 0; i <= credits; i++)
            {
                clock.Advance(i == 0 ? CreditTimeline.Intro + 1 : (clock.Duration - CreditTimeline.Intro) / (credits + 1));
                Assert.AreEqual(i, clock.Page);
            }
            Assert.IsFalse(clock.Finished);
            clock.Advance(clock.Duration);
            Assert.IsTrue(clock.Finished);
        }

        [Test]
        public void MissingScriptUsesChapterCardAndCustomScriptSkipsBlankRows()
        {
            string dir = Path.Combine(Path.GetTempPath(), "ClassicCredits-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                Assert.IsNull(EndingCredits.Load(dir));
                File.WriteAllText(Path.Combine(dir, "ending.json"),
                    "{\"version\":1,\"picture\":\"../outside\",\"music\":\"theme\",\"credits\":[null,{}," +
                    "{\"role\":\"Art\",\"name\":\"Sea\"},{\"role\":\"   \",\"name\":\"Skipped\"}]}");
                var script = EndingCredits.Load(dir);
                Assert.IsNull(script.Picture);
                Assert.AreEqual("theme", script.Music);
                Assert.AreEqual(1, script.Credits.Length);
                Assert.AreEqual("Sea", script.Credits[0].Name);
                Assert.AreEqual(1, script.PageCount);
            }
            finally
            {
                File.Delete(Path.Combine(dir, "ending.json"));
                Directory.Delete(dir);
            }
        }
    }
}
