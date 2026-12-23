using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;

byte[] data = File.ReadAllBytes(Path.Combine("..", "..", "..", "fixtures", "June.magpass"));


// 1. ReadHeader
Header h = MagPortCore.ReadHeader(data);
Check("ReadHeader: manifest length", h.manifestLength == 4804);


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


// 7. ConstructDataSection (+ AppendEntryData)
// ConstructDataSection: rebuild the data section and repack the whole file
JObject rebuiltJ = (JObject)j.DeepClone();                 // safety copy (caller's job)
byte[] newDataSection = MagPortCore.ConstructDataSection(rebuiltJ, data, h);
byte[] rebuiltFile = MagPortCore.Pack(rebuiltJ, newDataSection);

// Offsets are recomputed: avatar first (0), then TSC slot1 right after it (77)
var avatarImg = rebuiltJ["profile"]!["public"]!["avatar"]!["image"]!;
var tscFirst  = rebuiltJ["games"]!["me.junesaturn.theswordcinema"]!["entries"]![0]!;
Check("ConstructDataSection: avatar offset is 0",          (long)avatarImg["offset"]! == 0);
Check("ConstructDataSection: TSC slot1 offset is 77",      (long)tscFirst["offset"]! == 77);
Check("ConstructDataSection: data section is 1,480 B",     newDataSection.Length == 1480);

// Whole file must be byte-identical to the original
Check("ConstructDataSection: rebuilt file length 6,316 B", rebuiltFile.Length == 6316);
Check("ConstructDataSection: rebuilt file identical",      rebuiltFile.SequenceEqual(data));

// The original manifest must stay untouched (DeepClone worked)
Check("ConstructDataSection: original manifest unchanged", !ReferenceEquals(j, rebuiltJ) && JToken.DeepEquals(j, rebuiltJ));


// 8. SaveFileSafely
string saveDir = Path.Combine(Path.GetTempPath(), "MagPortTester_" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(saveDir);

try
{
    string savePath = Path.Combine(saveDir, "Test.magpass");
    byte[] saveA = { 1, 2, 3, 4, 5 };
    byte[] saveB = { 9, 8, 7 };
    byte[] saveC = { 4, 4 };

    // 1. First save: there is no original file yet
    MagPortCore.SaveFileSafely(savePath, saveA);
    Check("SaveFileSafely: first save writes A", File.ReadAllBytes(savePath).SequenceEqual(saveA));
    Check("SaveFileSafely: first save makes no .bak", !File.Exists(savePath + ".bak"));
    Check("SaveFileSafely: first save leaves no .tmp", !File.Exists(savePath + ".tmp"));

    // 2. Second save: B replaces A, and A becomes the backup
    MagPortCore.SaveFileSafely(savePath, saveB);
    Check("SaveFileSafely: second save writes B", File.ReadAllBytes(savePath).SequenceEqual(saveB));
    Check("SaveFileSafely: .bak holds A", File.Exists(savePath + ".bak") && File.ReadAllBytes(savePath + ".bak").SequenceEqual(saveA));
    Check("SaveFileSafely: second save leaves no .tmp", !File.Exists(savePath + ".tmp"));

    // 3. Third save: only the latest backup is kept
    MagPortCore.SaveFileSafely(savePath, saveC);
    Check("SaveFileSafely: .bak is updated to B", File.ReadAllBytes(savePath + ".bak").SequenceEqual(saveB));

    // 4. Failed write: a folder is sitting on the .tmp path, so the write fails
    Directory.CreateDirectory(savePath + ".tmp");
    Check("SaveFileSafely: failed save shows RED NOTICE", SaveFailsWithRedNotice(savePath, saveA));
    Check("SaveFileSafely: failed save keeps the original", File.ReadAllBytes(savePath).SequenceEqual(saveC));
    Check("SaveFileSafely: failed save keeps the .bak", File.ReadAllBytes(savePath + ".bak").SequenceEqual(saveB));

    // 5. The folder does not exist
    string noFolder = Path.Combine(saveDir, "nowhere", "Test.magpass");
    Check("SaveFileSafely: missing folder shows RED NOTICE", SaveFailsWithRedNotice(noFolder, saveA));
}
finally
{
    Directory.Delete(saveDir, true);
}

bool SaveFailsWithRedNotice(string path, byte[] bytes)
{
    try { MagPortCore.SaveFileSafely(path, bytes); return false; }
    catch (Exception e) { return e is IOException && e.Message.Contains("RED NOTICE"); }
}


// 9. LoadMagPass & SaveMagPass (runs on a copy in a temporary folder, never touches the fixture)
string passDir = Path.Combine(Path.GetTempPath(), "MagPortTester_" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(passDir);

try
{
    string passPath = Path.Combine(passDir, "June.magpass");
    File.Copy(Path.Combine("..", "..", "..", "fixtures", "June.magpass"), passPath);
    byte[] passBytes = File.ReadAllBytes(passPath);

    // 1. Load
    MagPass loadedPass = MagPort.LoadMagPass(passPath);
    Check("LoadMagPass: reads the display name", MagPort.GetName(loadedPass) == "June");
    Check("LoadMagPass: does not change the file", File.ReadAllBytes(passPath).SequenceEqual(passBytes));

    // 2. Load must reject broken files
    string brokenPath = Path.Combine(passDir, "Broken.magpass");

    byte[] brokenManifest = (byte[])passBytes.Clone();
    brokenManifest[40] ^= 0xFF;   // damage one byte inside the manifest
    File.WriteAllBytes(brokenPath, brokenManifest);
    Check("LoadMagPass: rejects a corrupted manifest", Throws(() => MagPort.LoadMagPass(brokenPath)));

    File.WriteAllBytes(brokenPath, new byte[] { 1, 2, 3 });
    Check("LoadMagPass: rejects a file that is not a MagPass", Throws(() => MagPort.LoadMagPass(brokenPath)));

    // 3. Save without changes: the file must stay identical
    MagPort.SaveMagPass(passPath, loadedPass);
    Check("SaveMagPass: unchanged pass stays identical", File.ReadAllBytes(passPath).SequenceEqual(passBytes));
    Check("SaveMagPass: leaves a .bak", File.Exists(passPath + ".bak"));
    Check("SaveMagPass: leaves no .tmp", !File.Exists(passPath + ".tmp"));

    // 4. Save the same object again: data, header and manifest must still match each other
    MagPort.SaveMagPass(passPath, loadedPass);
    Check("SaveMagPass: can save twice in a row", File.ReadAllBytes(passPath).SequenceEqual(passBytes));

    // 5. Save to a new path, then load it back
    string copyPath = Path.Combine(passDir, "Copy.magpass");
    MagPort.SaveMagPass(copyPath, loadedPass);
    Check("SaveMagPass: saves to a new path", File.ReadAllBytes(copyPath).SequenceEqual(passBytes));
    Check("SaveMagPass: saved file loads again", MagPort.GetName(MagPort.LoadMagPass(copyPath)) == "June");
}
finally
{
    Directory.Delete(passDir, true);
}


// 10. SetName (rename -> save -> load, on a copy in a temporary folder)
string nameDir = Path.Combine(Path.GetTempPath(), "MagPortTester_" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(nameDir);

try
{
    string namePath = Path.Combine(nameDir, "June.magpass");
    File.Copy(Path.Combine("..", "..", "..", "fixtures", "June.magpass"), namePath);
    byte[] nameBytes = File.ReadAllBytes(namePath);
    MagPass namedPass = MagPort.LoadMagPass(namePath);

    // 1. Rename in memory only: the file must not change yet
    MagPort.SetName("준석 👍", namedPass);
    Check("SetName: changes the name in memory", MagPort.GetName(namedPass) == "준석 👍");
    Check("SetName: does not touch the file", File.ReadAllBytes(namePath).SequenceEqual(nameBytes));

    // 2. Save and load it back
    MagPort.SaveMagPass(namePath, namedPass);
    byte[] renamedBytes = File.ReadAllBytes(namePath);
    Check("SetName: new name survives save and load", MagPort.GetName(MagPort.LoadMagPass(namePath)) == "준석 👍");
    Check("SetName: file size changed with the name", renamedBytes.Length != nameBytes.Length);

    // The data section is the last 1,480 B of the fixture and must stay the same
    Check("SetName: avatar and game data survive", renamedBytes.TakeLast(1480).SequenceEqual(nameBytes.TakeLast(1480)));

    // 3. Change it back: the file must return to the original bytes
    MagPort.SetName("June", namedPass);
    MagPort.SaveMagPass(namePath, namedPass);
    Check("SetName: renaming back restores the original file", File.ReadAllBytes(namePath).SequenceEqual(nameBytes));

    // 4. Allowed names
    MagPort.SetName("  June  ", namedPass);
    Check("SetName: trims spaces", MagPort.GetName(namedPass) == "June");
    Check("SetName: accepts 1 character", !Throws(() => MagPort.SetName("J", namedPass)));
    Check("SetName: accepts 32 characters", !Throws(() => MagPort.SetName(new string('a', 32), namedPass)));
    Check("SetName: accepts 32 emojis", !Throws(() => MagPort.SetName(string.Concat(Enumerable.Repeat("👍", 32)), namedPass)));

    // 5. Refused names must leave the current name alone
    MagPort.SetName("June", namedPass);
    Check("SetName: refuses null", Throws(() => MagPort.SetName(null!, namedPass)));
    Check("SetName: refuses an empty name", Throws(() => MagPort.SetName("", namedPass)));
    Check("SetName: refuses spaces only", Throws(() => MagPort.SetName("   ", namedPass)));
    Check("SetName: refuses 33 characters", Throws(() => MagPort.SetName(new string('a', 33), namedPass)));
    Check("SetName: refuses a line break", Throws(() => MagPort.SetName("Ju\nne", namedPass)));
    Check("SetName: refused names keep the old name", MagPort.GetName(namedPass) == "June");
}
finally
{
    Directory.Delete(nameDir, true);
}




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