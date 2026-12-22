using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Ked.Samples.UI
{
    // 원문 지문과 후보를 함께 보관한다. 슬롯, PlayerPrefs, 편집 원본에는 쓰지 않는다.
    internal sealed class DialogueDesign
    {
        internal string Digest { get; private set; }
        internal int? Bottom { get; private set; }
        internal int? Size { get; private set; }
        internal byte[] Image { get; private set; }
        internal string ImageKey { get; private set; }
        internal string Property { get; private set; }
        internal string Reason { get; private set; }
        private long _imageStamp;
        internal bool Valid => Reason == null;

        internal JObject Feedback(bool displayed)
        {
            if (Digest == null) return null; // 원문을 읽지 못한 경우 다른 수정본에 오류를 귀속하지 않는다.
            var report = new JObject { ["screen"] = "dialogue", ["digest"] = Digest,
                ["state"] = !Valid ? "rejected" : displayed ? "displayed" : "pending" };
            if (!Valid) { report["property"] = Property; report["reason"] = Reason; }
            return report;
        }

        internal void Reject(string property, string reason)
        {
            Property = property;
            Reason = reason;
            Image = null;
            ImageKey = null;
        }

        private static string Hash(byte[] data)
        {
            using var sha = SHA256.Create();
            return BitConverter.ToString(sha.ComputeHash(data)).Replace("-", "").ToLowerInvariant();
        }

        private static bool CheckPath(string file)
        {
            try
            {
                if ((File.GetAttributes(file) & FileAttributes.ReparsePoint) != 0)
                    throw new InvalidDataException("Linked paths are not allowed");
                return true;
            }
            catch (FileNotFoundException) { return false; }
            catch (DirectoryNotFoundException) { return false; }
        }

        private static byte[] Bytes(string path, int limit)
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
            if (stream.Length > limit) throw new InvalidDataException("File exceeds " + limit + " bytes");
            byte[] bytes = new byte[(int)stream.Length];
            int read = 0;
            while (read < bytes.Length)
            {
                int n = stream.Read(bytes, read, bytes.Length - read);
                if (n == 0) throw new EndOfStreamException();
                read += n;
            }
            if (stream.ReadByte() >= 0) throw new IOException();
            return bytes;
        }

        // Json.NET이 허용하는 주석·작은따옴표·비표준 숫자·끝 쉼표는 Launcher와 같이 거절한다.
        private static readonly Regex Token = new Regex(
            @"\G(?:[ \r\n\t]+|[{}:,]|-?(?:0(?![0-9])|[1-9][0-9]*)(?:[.][0-9]+)?(?:[eE][+-]?[0-9]+)?|true|false|null|""(?:[^""\\\x00-\x1f]|\\(?:[""\\/bfnrt]|u[0-9a-fA-F]{4}))*"")",
            RegexOptions.CultureInvariant);

        private static JObject Parse(byte[] bytes)
        {
            string text = new UTF8Encoding(false, true).GetString(bytes);
            char last = ' ';
            for (int i = 0; i < text.Length;)
            {
                var match = Token.Match(text, i);
                if (!match.Success || (text[i] == '}' && last == ',')) throw new JsonException();
                if (!char.IsWhiteSpace(text[i])) last = text[i];
                i += match.Length;
            }
            using var reader = new JsonTextReader(new StringReader(text)) { MaxDepth = 8, DateParseHandling = DateParseHandling.None };
            var result = JObject.Load(reader, new JsonLoadSettings { DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error });
            if (reader.Read()) throw new JsonException();
            return result;
        }

        internal static DialogueDesign Read(string root, DialogueDesign previous = null)
        {
            var value = new DialogueDesign();
            string field = "dialogue";
            try
            {
                string game = Path.Combine(root, "game");
                string ui = Path.Combine(game, "ui");
                string file = Path.Combine(ui, "overrides.json");
                bool exists = CheckPath(root) && CheckPath(game) && CheckPath(ui) && CheckPath(file);
                byte[] bytes = exists ? Bytes(file, 65536) : Array.Empty<byte>();
                value.Digest = Hash(bytes);
                if (!exists) return value;
                if (previous?.Valid == true && previous.Digest == value.Digest && previous.Image == null)
                    return previous;
                var json = Parse(bytes);
                if (json.Count != 2 || json["formatVersion"]?.Type != JTokenType.Integer ||
                    json["formatVersion"].ToString() != "1" || !(json["dialogue"] is JObject props))
                    throw new InvalidDataException("Expected formatVersion 1 and dialogue object");
                foreach (var p in props.Properties())
                    if (p.Name != "bottom" && p.Name != "size" && p.Name != "image")
                        throw new InvalidDataException("Unsupported dialogue property");

                int? Number(string name, int min, int max)
                {
                    field = name;
                    if (!props.TryGetValue(name, out var token)) return null;
                    if (token.Type != JTokenType.Integer || !int.TryParse(token.ToString(), out int n) || n < min || n > max)
                        throw new InvalidDataException($"Expected integer {min}..{max}");
                    return n;
                }
                value.Bottom = Number("bottom", 0, 360);
                value.Size = Number("size", 16, 60);
                field = "image";
                if (!props.TryGetValue("image", out var image)) return value;
                if (image.Type != JTokenType.String || !Regex.IsMatch((string)image, @"\Agame/ui/images/[a-f0-9]{64}\.png\z"))
                    throw new InvalidDataException("Expected game/ui/images/<sha256>.png");
                var path = Path.Combine(root, (string)image);
                if (!CheckPath(Path.Combine(ui, "images")) || !CheckPath(path))
                    throw new InvalidDataException("PNG missing");
                var info = new FileInfo(path);
                value._imageStamp = info.LastWriteTimeUtc.Ticks;
                if (previous?.Valid == true && previous.Digest == value.Digest && previous.Image != null &&
                    previous._imageStamp == value._imageStamp && previous.Image.Length == info.Length)
                    return previous;
                var png = Bytes(path, 8388608);
                DialoguePng.Validate(png);
                if ((string)image != "game/ui/images/" + Hash(png) + ".png")
                    throw new InvalidDataException("PNG SHA-256 mismatch");
                value.Image = png;
                value.ImageKey = (string)image;
            }
            catch (InvalidDataException e) { value.Reject(field, e.Message.StartsWith("PNG") || e.Message.StartsWith("Expected") ||
                e.Message.StartsWith("Unsupported") || e.Message.StartsWith("Linked") || e.Message.StartsWith("File exceeds")
                ? e.Message : "PNG decompression failed"); }
            catch (Exception e) when (e is JsonException || e is DecoderFallbackException || e is OverflowException)
            { value.Reject(field, "Invalid UTF-8 JSON or duplicate key"); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is System.Security.SecurityException || e is ArgumentException || e is NotSupportedException)
            { value.Reject(field, "File is unavailable or access was denied"); }
            return value;
        }
    }
}
