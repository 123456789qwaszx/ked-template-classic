using System;
using System.IO;
using NUnit.Framework;

[TestFixture, NonParallelizable]
public class PlayerRegistrationTests
{
    [Test]
    public void 작품별_실행은_공용_자리를_만들거나_덮지_않고_독립_실행은_갱신한다()
    {
        string root = Directory.CreateTempSubdirectory().FullName;
        const string flag = "KED_PLAYER_SKIP_REGISTRATION";
        string original = Environment.GetEnvironmentVariable(flag);
        try
        {
            string location = Path.Combine(root, "Ked", "programs", "player.txt");
            string local = Path.Combine(root, "Local");
            string shared = Path.Combine(root, "Shared");
            File.WriteAllText(local + ".exe", "local");
            File.WriteAllText(shared + ".exe", "shared");
            Environment.SetEnvironmentVariable(flag, "1");
            PlayerRegistration.Write(local + "_Data", "Ked", root);
            Assert.That(File.Exists(location), Is.False);

            Environment.SetEnvironmentVariable(flag, null);
            PlayerRegistration.Write(shared + "_Data", "Ked", root);
            Assert.That(File.ReadAllText(location), Is.EqualTo(shared + ".exe"));
            Environment.SetEnvironmentVariable(flag, "1");
            PlayerRegistration.Write(local + "_Data", "Ked", root);
            Assert.That(File.ReadAllText(location), Is.EqualTo(shared + ".exe"));

            Environment.SetEnvironmentVariable(flag, null);
            PlayerRegistration.Write(local + "_Data", "Ked", root);
            Assert.That(File.ReadAllText(location), Is.EqualTo(local + ".exe"));
            Assert.That(Directory.GetFiles(root, "*.tmp", SearchOption.AllDirectories), Is.Empty);
        }
        finally
        {
            Environment.SetEnvironmentVariable(flag, original);
            Directory.Delete(root, true);
        }
    }
}
