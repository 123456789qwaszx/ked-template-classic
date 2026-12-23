using System;
using System.IO;
using System.Linq;
using Ked.Progression.Save;
using Ked.Samples.UI;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Newtonsoft.Json.Serialization;
using NUnit.Framework;

public sealed class ClassicSlotIndexTests
{
    private string _root, _primary, _file, _backup;
    private ClassicSlotIndex _index;

    [SetUp]
    public void SetUp()
    {
        _root = Path.Combine(Path.GetTempPath(), "classic-slots-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
        _primary = Path.Combine(_root, "save-slots.json");
        _file = Path.Combine(_root, "classic", "slots.json");
        _backup = Path.Combine(_root, "classic", "before-slots");
        _index = new ClassicSlotIndex(_root);
    }

    [TearDown]
    public void TearDown() => Directory.Delete(_root, true);

    private static SaveSlotEntry Entry(string id, int minute = 1) => new()
    {
        Id = id, DataKey = "body-" + id, ChapterId = "summer", SavedAtUtc = $"2026-12-22T12:{minute:D2}:00Z"
    };

    private SaveSlotEntry[] Save(params SaveSlotEntry[] entries)
    {
        var file = new SaveSlotIndexFile { FormatVersion = SaveFormat.SaveSlotVersion, Slots = entries.ToList() };
        File.WriteAllText(_primary, JsonConvert.SerializeObject(file, new JsonSerializerSettings
        {
            ContractResolver = new CamelCasePropertyNamesContractResolver()
        }));
        return entries;
    }

    [Test]
    public void MigrationKeepsOriginalsAndReservesNumbersForMissingBodies()
    {
        var entries = Save(Entry("old"), Entry("b", 2), Entry("a", 2));
        string original = File.ReadAllText(_primary);
        string body = Path.Combine("save-slot-data", "body-b.json");
        Directory.CreateDirectory(Path.Combine(_root, "save-slot-data"));
        File.WriteAllText(Path.Combine(_root, body), "original body");
        File.WriteAllText(Path.Combine(_root, "reading.json"), "original history");
        Directory.CreateDirectory(Path.Combine(_root, "classic", "thumbs"));
        File.WriteAllText(Path.Combine(_root, "classic", "thumbs", "b.png"), "original thumb");
        File.WriteAllText(Path.Combine(_root, "classic", "quick.json"), "original quick");
        Assert.IsTrue(_index.Sync(entries.Reverse().ToList()));
        Assert.AreEqual(1, _index.Number("a"));
        Assert.AreEqual(2, _index.Number("b"));
        Assert.AreEqual(3, _index.Number("old"));
        Assert.AreEqual(original, File.ReadAllText(_primary));
        Assert.AreEqual(original, File.ReadAllText(Path.Combine(_backup, "save-slots.json")));
        Assert.AreEqual("original body", File.ReadAllText(Path.Combine(_backup, body)));
        Assert.AreEqual("original body", File.ReadAllText(Path.Combine(_root, body)));
        Assert.AreEqual("original history", File.ReadAllText(Path.Combine(_backup, "reading.json")));
        Assert.AreEqual("original thumb", File.ReadAllText(Path.Combine(_backup, "classic", "thumbs", "b.png")));
        Assert.AreEqual("original quick", File.ReadAllText(Path.Combine(_backup, "classic", "quick.json")));
    }

    [Test]
    public void OverwriteAndRenameKeepNumberAndLockAcrossRestarts()
    {
        var a = Entry("a");
        var b = Entry("b", 2);
        Assert.IsTrue(_index.Sync(Save(a, b)));
        Assert.IsTrue(_index.SetLocked(a.Id, true));
        a.SavedAtUtc = Entry("a", 7).SavedAtUtc;
        a.Label = "changed";
        a.DataKey = "new-key";
        var reopened = new ClassicSlotIndex(_root);
        Assert.IsTrue(reopened.Sync(Save(b, a)));
        Assert.AreEqual(2, reopened.Number("a"));
        Assert.IsTrue(reopened.Locked("a"));
        StringAssert.Contains("new-key", File.ReadAllText(_file));
        StringAssert.DoesNotContain("new-key", File.ReadAllText(Path.Combine(_backup, "save-slots.json")));
        Assert.IsTrue(reopened.SetLocked(a.Id, false));
        Assert.IsTrue(_index.Sync(new[] { a, b }));
        Assert.IsFalse(_index.Locked("a"));
        Assert.IsFalse(_index.SetLocked("unknown", true));
    }

    [Test]
    public void OnlyExplicitAssignmentReusesHolesEvenAfterLastSlotWasDeleted()
    {
        var a = Entry("a");
        var b = Entry("b");
        var c = Entry("c");
        Assert.IsTrue(_index.Sync(Save(a, b, c)));
        Assert.IsTrue(_index.Sync(Save(b)));
        _index = new ClassicSlotIndex(_root);
        var d = Entry("d", 5);
        Assert.IsTrue(_index.Sync(Save(d, b)));
        Assert.AreEqual(0, _index.Number("a"));
        Assert.AreEqual(2, _index.Number("b"));
        Assert.AreEqual(4, _index.Number("d"));
        var added = Save(b, d, Entry("copy"));
        string original = File.ReadAllText(_file);
        Assert.IsFalse(_index.Sync(added, "copy", 2));
        Assert.IsFalse(_index.Sync(added, "d", 1));
        Assert.IsFalse(_index.Sync(added, "other", 1));
        Assert.AreEqual(original, File.ReadAllText(_file));
        Assert.IsTrue(_index.Sync(added, "copy", 1));
        Assert.AreEqual(1, _index.Number("copy"));
        Assert.IsFalse(_index.Locked("copy"));
    }

    [Test]
    public void FirstSaveCanUseAnotherPage()
    {
        Assert.IsTrue(_index.Sync(Array.Empty<SaveSlotEntry>()));
        Assert.IsFalse(File.Exists(_primary));
        Assert.IsTrue(_index.Sync(Save(Entry("first")), "first", 9));
        Assert.AreEqual(9, _index.Number("first"));
        Assert.IsTrue(_index.Sync(Save(Entry("first"), Entry("next", 2))));
        Assert.AreEqual(10, _index.Number("next"));
    }

    [TestCase(true)]
    [TestCase(false)]
    public void AReservedHoleSurvivesAnInterruptedCreateOrDuplicate(bool restart)
    {
        var a = Entry("a");
        var c = Entry("c");
        Assert.IsTrue(_index.Sync(Save(a, Entry("b"), c)));
        Assert.IsTrue(_index.Sync(Save(a, c)));
        Assert.IsTrue(_index.SetLocked("c", true));
        string source = File.ReadAllText(_primary);
        Assert.IsTrue(_index.Reserve(2));
        Assert.AreEqual(source, File.ReadAllText(_primary));
        Assert.IsFalse(_index.Reserve(4));
        Assert.IsFalse(_index.SetLocked("c", false));

        var rows = Save(c, Entry("copy"), a);
        if (restart) _index = new ClassicSlotIndex(_root);
        Assert.IsTrue(restart ? _index.Sync(rows) : _index.Sync(rows, "copy", 2));
        Assert.AreEqual(2, _index.Number("copy"));
        Assert.IsFalse(_index.Locked("copy"));
        Assert.AreEqual(3, _index.Number("c"));
        Assert.IsTrue(_index.Locked("c"));
        Assert.IsTrue(_index.Sync(Save(a, c, Entry("copy"), Entry("later"))));
        Assert.AreEqual(4, _index.Number("later"));
    }

    [Test]
    public void UncommittedReservationClearsWithoutConsumingANumber()
    {
        Assert.IsFalse(_index.Reserve(1));
        Assert.IsTrue(_index.Sync(Array.Empty<SaveSlotEntry>()));
        string original = File.ReadAllText(_file);
        Assert.IsTrue(_index.Reserve(9));
        _index = new ClassicSlotIndex(_root);
        Assert.IsTrue(_index.Sync(Array.Empty<SaveSlotEntry>()));
        Assert.AreEqual(original, File.ReadAllText(_file));
        Assert.IsTrue(_index.Sync(Save(Entry("later"))));
        Assert.AreEqual(1, _index.Number("later"));
    }

    [Test]
    public void ReserveRejectsOccupiedInvalidAndStaleTargets()
    {
        var a = Entry("a");
        Assert.IsTrue(_index.Sync(Save(a)));
        string original = File.ReadAllText(_file);
        Assert.IsFalse(_index.Reserve(0));
        Assert.IsFalse(_index.Reserve(-1));
        Assert.IsFalse(_index.Reserve(1));
        Save(a, Entry("b"));
        Assert.IsFalse(_index.Reserve(2));
        Assert.AreEqual(original, File.ReadAllText(_file));
    }

    [TestCase("multiple")]
    [TestCase("deleted")]
    [TestCase("replaced")]
    [TestCase("wrong-number")]
    [TestCase("wrong-id")]
    public void AmbiguousReservationDoesNotChangeEitherFile(string failure)
    {
        var a = Entry("a");
        Assert.IsTrue(_index.Sync(Save(a)));
        Assert.IsTrue(_index.Reserve(7));
        string reserved = File.ReadAllText(_file);
        if (failure == "replaced") a.DataKey = "new-body";
        var rows = failure switch
        {
            "multiple" => Save(a, Entry("new"), Entry("other")),
            "deleted" => Save(Entry("new")),
            _ => Save(a, Entry("new")),
        };
        string primary = File.ReadAllText(_primary);
        _index = new ClassicSlotIndex(_root);
        Assert.IsFalse(failure switch
        {
            "wrong-id" => _index.Sync(rows, "other", 7),
            "wrong-number" => _index.Sync(rows, "new", 8),
            _ => _index.Sync(rows),
        });
        Assert.IsFalse(_index.Reserve(3));
        Assert.AreEqual(reserved, File.ReadAllText(_file));
        Assert.AreEqual(primary, File.ReadAllText(_primary));
    }

    [Test]
    public void InvalidOrStaleListsCannotCreateIndex()
    {
        var b = Entry("b");
        b.DataKey = "body-A";
        Assert.IsFalse(_index.Sync(Save(Entry("a"), b)));
        b.DataKey = "../bad";
        Assert.IsFalse(_index.Sync(Save(b)));
        b.DataKey = "other";
        b.Id = "a";
        Assert.IsFalse(_index.Sync(Save(Entry("a"), b)));
        Save(Entry("a"));
        Assert.IsFalse(_index.Sync(new[] { b }));
        File.Move(_primary, _primary + ".bak");
        Assert.IsFalse(_index.Sync(Array.Empty<SaveSlotEntry>()));
        File.WriteAllText(_primary, "{");
        Assert.IsFalse(_index.Sync(new[] { Entry("a") }));
        Assert.IsFalse(File.Exists(_file));
        Assert.IsFalse(Directory.Exists(_backup));
    }

    [Test]
    public void ADisappearingPrimaryCannotBeMistakenForAnEmptyLibrary()
    {
        Assert.IsTrue(_index.Sync(Save(Entry("a"))));
        Assert.IsTrue(_index.SetLocked("a", true));
        string original = File.ReadAllText(_file);
        File.Delete(_primary);
        Assert.IsFalse(new ClassicSlotIndex(_root).Sync(Array.Empty<SaveSlotEntry>()));
        Assert.IsFalse(_index.SetLocked("a", false));
        Assert.AreEqual(original, File.ReadAllText(_file));
    }

    [Test]
    public void UnwritableDestinationCannotStartAMigration()
    {
        Directory.CreateDirectory(_file);
        var entries = Save(Entry("a"));
        string original = File.ReadAllText(_primary);
        Assert.IsFalse(_index.Sync(entries));
        Assert.IsFalse(_index.SetLocked("a", true));
        Assert.AreEqual(original, File.ReadAllText(_primary));
        Assert.IsFalse(Directory.Exists(_backup));
    }

    [TestCase("missing")]
    [TestCase("wrong-type")]
    [TestCase("lock")]
    [TestCase("work")]
    [TestCase("number")]
    [TestCase("truncated")]
    public void DamagedCompanionDoesNotDiscardLocks(string damage)
    {
        var entries = Save(Entry("a"), Entry("b"));
        Assert.IsTrue(_index.Sync(entries));
        Assert.IsTrue(_index.SetLocked("a", true));
        var json = JObject.Parse(File.ReadAllText(_file));
        switch (damage)
        {
            case "lock": ((JObject)json["Slots"][0]).Remove("Locked"); break;
            case "wrong-type": json["Slots"][0]["Locked"] = 0; break;
            case "work": json["Work"] = Guid.NewGuid().ToString("N"); break;
            case "number": json["Slots"][1]["Number"] = 1; break;
        }
        if (damage == "missing") File.Delete(_file);
        else File.WriteAllText(_file, damage == "truncated" ? "{" : json.ToString());
        string before = AtomicFile.ReadAllTextOrNull(_file);
        Assert.IsFalse(_index.SetLocked("a", false));
        var reopened = new ClassicSlotIndex(_root);
        Assert.IsFalse(reopened.Sync(entries));
        Assert.IsFalse(reopened.SetLocked("b", true));
        Assert.AreEqual(before, AtomicFile.ReadAllTextOrNull(_file));
    }

    [Test]
    public void LockRequiresAnUnchangedSourceAndCompanion()
    {
        var entries = Save(Entry("a"), Entry("b"));
        Assert.IsTrue(_index.Sync(entries));
        var other = new ClassicSlotIndex(_root);
        Assert.IsTrue(other.Sync(entries));
        Assert.IsTrue(other.SetLocked("a", true));
        Assert.IsFalse(_index.SetLocked("b", true));
        Assert.IsTrue(_index.Sync(entries));
        Assert.IsTrue(_index.Locked("a"));
        Save(Entry("b"));
        Assert.IsFalse(_index.SetLocked("a", false));
        Assert.IsTrue(_index.Locked("a"));
    }
}
