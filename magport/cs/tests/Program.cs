using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;

byte[] data = File.ReadAllBytes(@"..\..\..\fixtures\June.magpass");

// 1. ReadHeader
Header h = MagPort.ReadHeader(data);
Check("ReadHeader: manifest length", h.manifestLength == 5744);

// 2. ReadManifest + ParseManifest
string text = MagPort.ReadManifest(data, h);
JObject j = MagPort.ParseManifest(text);
Check("ParseManifest: format", (string)j["format"]! == "magpass");

// 3. ReadEntryData: All entries in all games
JObject games = (JObject)j["games"]!;
foreach (JProperty game in games.Properties())
{
    foreach (JObject entry in (JArray)game.Value["entries"]!)
    {
        byte[] bytes = MagPort.ReadEntryData(data, h, entry);
        Check($"ReadEntryData: {game.Name}/{entry["path"]}", bytes.Length == (int)entry["size"]!);
    }
}

// 4. WriteHeader: Must match the first 32 bytes of the original.
byte[] rebuilt = MagPort.WriteHeader(h.manifestLength, h.crc32Checksum);
Check("WriteHeader: same as original", rebuilt.SequenceEqual(data.Take(32)));

// 5. Corrupted files must be rejected.
byte[] broken = (byte[])data.Clone();
broken[40] ^= 0xFF;   // Flip one byte inside the manifest.
Check("ReadManifest: rejects corrupted manifest", Throws(() => MagPort.ReadManifest(broken, h)));





// ---- HELPERS ----
void Check(string name, bool ok)
{
    Console.WriteLine($"{(ok ? "\u001b[34m PASS \u001b[0m" : "\u001b[31m FAIL \u001b[0m")} |  {name}");
}

bool Throws(Action action)
{
    try { action(); return false; }
    catch (ArgumentException) { return true; }
}