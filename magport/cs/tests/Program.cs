using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;

byte[] data = File.ReadAllBytes(Path.Combine("..", "..", "..", "fixtures", "June.magpass"));


// 1. ReadHeader
Header h = MagPortCore.ReadHeader(data);
Check("ReadHeader: manifest length", h.manifestLength == 4962);


// 2. ReadManifest + ParseManifest
string text = MagPortCore.ReadManifest(data, h);
JObject j = MagPortCore.ParseManifest(text);
Check("ParseManifest: format", (string)j["format"]! == "magpass");


// 3. ReadEntryData: All entries in all games
JObject games = (JObject)j["games"]!;
foreach (JProperty game in games.Properties())
{
    foreach (JObject entry in (JArray)game.Value["entries"]!)
    {
        byte[] bytes = MagPortCore.ReadEntryData(data, h, entry);
        Check($"ReadEntryData: {game.Name}/{entry["path"]}", bytes.Length == (int)entry["size"]!);
    }
}


// 4. WriteHeader: Must match the first 32 bytes of the original.
byte[] rebuilt = MagPortCore.WriteHeader(h.manifestLength, h.crc32Checksum);
Check("WriteHeader: same as original", rebuilt.SequenceEqual(data.Take(32)));


// 5. Corrupted files must be rejected.
byte[] broken = (byte[])data.Clone();
broken[40] ^= 0xFF;   // Flip one byte inside the manifest.
Check("ReadManifest: rejects corrupted manifest", Throws(() => MagPortCore.ReadManifest(broken, h)));


// 6. Pack: round trip (read -> Pack -> read again)
int dataStart = 32 + (int)h.manifestLength;
byte[] dataSection = data.Skip(dataStart).ToArray();   // Everything after the manifest

byte[] packed = MagPortCore.Pack(j, dataSection);

Header ph = MagPortCore.ReadHeader(packed);
JObject pj = MagPortCore.ParseManifest(MagPortCore.ReadManifest(packed, ph));
Check("Pack: header and manifest readable", (string)pj["format"]! == "magpass");

// Every entry must come out of the packed file the same as from the original
bool allSame = true;
foreach (JProperty game in ((JObject)pj["games"]!).Properties())
{
    foreach (JObject entry in (JArray)game.Value["entries"]!)
    {
        byte[] fromPacked = MagPortCore.ReadEntryData(packed, ph, entry);
        byte[] fromOriginal = MagPortCore.ReadEntryData(data, h, entry);
        if (!fromPacked.SequenceEqual(fromOriginal)) allSame = false;
    }
}
Check("Pack: every entry survives", allSame);

// Bonus: is the packed file identical to the original?
Console.WriteLine($"  original {data.Length} B / packed {packed.Length} B");
Console.WriteLine($"  manifest {h.manifestLength} B / {ph.manifestLength} B");
Console.WriteLine($"  identical: {packed.SequenceEqual(data)}");


// 7. AppendEntryData: rebuild the data section entry by entry, then Pack
JObject rebuiltJ = (JObject)j.DeepClone();
var ms = new MemoryStream();

// reserved first (avatar sits at offset 0), then games: same order as the original
foreach (string section in new[] { "reserved", "games" })
{
    if (rebuiltJ[section] is not JObject areas) continue;

    foreach (JProperty game in areas.Properties())
    {
        var newEntries = new JArray();

        foreach (JObject entry in (JArray)game.Value["entries"]!)
        {
            byte[] content = MagPortCore.ReadEntryData(data, h, entry);
            JObject card = MagPortCore.AppendEntry(ms, (string)entry["path"]!, content);
            newEntries.Add(card);
        }

        game.Value["entries"] = newEntries;
    }
}

byte[] rebuiltFile = MagPortCore.Pack(rebuiltJ, ms.ToArray());
Check("AppendEntryData: rebuilt file identical to original", rebuiltFile.SequenceEqual(data));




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