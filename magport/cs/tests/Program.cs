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


// 7. ConstructDataSection (rebuild the data section and repack the whole file)
string originalManifest = j.ToString();

// Nothing pending: every byte comes from the old file, so the result must be identical
var noPendingData = new Dictionary<(string, string), byte[]>();
JObject rebuiltJ = (JObject)j.DeepClone();   // ConstructDataSection edits the manifest it receives
byte[] newDataSection = MagPortCore.ConstructDataSection(rebuiltJ, data, h, noPendingData);
byte[] rebuiltFile = MagPortCore.Pack(rebuiltJ, newDataSection);

// The avatar comes first (0), then TSC slot1 right after it (77)
JToken avatarImg = rebuiltJ["profile"]!["public"]!["avatar"]!["image"]!;
JToken tscFirst = rebuiltJ["games"]!["me.junesaturn.theswordcinema"]!["entries"]![0]!;
Check("ConstructDataSection: avatar offset is 0", (long)avatarImg["offset"]! == 0);
Check("ConstructDataSection: TSC slot1 offset is 77", (long)tscFirst["offset"]! == 77);
Check("ConstructDataSection: data section is 1,480 B", newDataSection.Length == 1480);
Check("ConstructDataSection: rebuilt file identical", rebuiltFile.SequenceEqual(data));

// A pending avatar (100 B): used instead of the old one (77 B), and the rest shifts by 23 B
byte[] pendingAvatar = Enumerable.Repeat((byte)0xAB, 100).ToArray();
var onePendingData = new Dictionary<(string, string), byte[]> { [("profile", "avatar.png")] = pendingAvatar };
JObject pendingJ = (JObject)j.DeepClone();
byte[] pendingSection = MagPortCore.ConstructDataSection(pendingJ, data, h, onePendingData);

JToken pendingFirst = pendingJ["games"]!["me.junesaturn.theswordcinema"]!["entries"]![0]!;
Check("ConstructDataSection: uses the pending avatar", pendingSection.Take(100).SequenceEqual(pendingAvatar));
Check("ConstructDataSection: TSC slot1 offset moves to 100", (long)pendingFirst["offset"]! == 100);
Check("ConstructDataSection: game data stays the same", pendingSection.Skip(100).SequenceEqual(newDataSection.Skip(77)));

// Only the copies were edited
Check("ConstructDataSection: original manifest unchanged", j.ToString() == originalManifest);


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
    MagPort.SetName("니콜 👍", namedPass);
    Check("SetName: changes the name in memory", MagPort.GetName(namedPass) == "니콜 👍");
    Check("SetName: does not touch the file", File.ReadAllBytes(namePath).SequenceEqual(nameBytes));
 
    // 2. Save and load back a name in each script
    (string script, string name)[] testNames =
    {
        ("Korean", "니콜"),
        ("Japanese", "ニコル にこる"),
        ("Simplified Chinese", "妮可尔"),
        ("Traditional Chinese", "妮可爾"),
        ("Thai", "นิโคล"),
        ("Cyrillic", "Николь"),
        ("Greek", "Νικόλ"),
        ("Arabic", "نيكول"),
        ("Hebrew", "ניקול"),
        ("Devanagari", "निकोल"),
        ("Bengali", "নিকোল"),
        ("Tamil", "நிக்கோல்"),
        ("Georgian", "ნიკოლ"),
        ("Armenian", "Նիկոլ"),
        ("Vietnamese", "Nicole"),
        ("French", "Nicole"),
        ("Emoji", "👍🎮"),
        ("Mixed scripts", "Nicole 니콜 ニコル Николь 👍"),
    };
 
    foreach (var (script, name) in testNames)
    {
        MagPort.SetName(name, namedPass);
        MagPort.SaveMagPass(namePath, namedPass);
        byte[] renamedBytes = File.ReadAllBytes(namePath);
 
        Check($"SetName: {script} name survives save and load", MagPort.GetName(MagPort.LoadMagPass(namePath)) == name);
 
        // The data section is the last 1,480 B of the fixture and must stay the same
        Check($"SetName: {script} name keeps avatar and game data", renamedBytes.TakeLast(1480).SequenceEqual(nameBytes.TakeLast(1480)));
    }
 
    // 3. Change it back: the file must return to the original bytes
    MagPort.SetName("June", namedPass);
    MagPort.SaveMagPass(namePath, namedPass);
    Check("SetName: renaming back restores the original file", File.ReadAllBytes(namePath).SequenceEqual(nameBytes));
 
    // 4. Length limit: count the characters people see, not C# chars
    // Each of these looks like 1 character, but most of them are 2 or more chars in C#
    (string script, string character)[] testCharacters =
    {
        ("Latin", "a"),
        ("Korean", "콜"),
        ("Decomposed Korean", "\u110F\u1169\u11AF"),   // the 3 parts of "콜"
        ("Chinese", "妮"),
        ("Thai", "นิ"),
        ("Arabic with a vowel mark", "بَ"),
        ("Hebrew with a vowel mark", "שָ"),
        ("Devanagari", "नि"),
        ("Emoji", "👍"),
    };
 
    foreach (var (script, character) in testCharacters)
    {
        string name32 = string.Concat(Enumerable.Repeat(character, 32));
        string name33 = string.Concat(Enumerable.Repeat(character, 33));
 
        Check($"SetName: accepts 32 characters ({script})", !Throws(() => MagPort.SetName(name32, namedPass)));
        Check($"SetName: refuses 33 characters ({script})", Throws(() => MagPort.SetName(name33, namedPass)));
    }
 
    // 5. Other allowed names
    MagPort.SetName("  June  ", namedPass);
    Check("SetName: trims spaces", MagPort.GetName(namedPass) == "June");
    Check("SetName: accepts 1 character", !Throws(() => MagPort.SetName("J", namedPass)));
 
    // 6. Refused names must leave the current name alone
    MagPort.SetName("June", namedPass);
    Check("SetName: refuses null", Throws(() => MagPort.SetName(null!, namedPass)));
    Check("SetName: refuses an empty name", Throws(() => MagPort.SetName("", namedPass)));
    Check("SetName: refuses spaces only", Throws(() => MagPort.SetName("   ", namedPass)));
    Check("SetName: refuses a line break", Throws(() => MagPort.SetName("Ju\nne", namedPass)));
    Check("SetName: refused names keep the old name", MagPort.GetName(namedPass) == "June");
}
finally
{
    Directory.Delete(nameDir, true);
}


// 11. SetAvatar (change -> save -> load, on a copy in a temporary folder)
string avatarDir = Path.Combine(Path.GetTempPath(), "MagPortTester_" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(avatarDir);
 
try
{
    string avatarPath = Path.Combine(avatarDir, "June.magpass");
    File.Copy(Path.Combine("..", "..", "..", "fixtures", "June.magpass"), avatarPath);
    byte[] avatarFileBytes = File.ReadAllBytes(avatarPath);
    MagPass avatarPass = MagPort.LoadMagPass(avatarPath);
 
    // Not a real PNG: MagPort only stores the bytes. 200 B, so every game entry must shift
    byte[] newImage = Enumerable.Range(0, 200).Select(i => (byte)i).ToArray();
    byte[] expectedImage = (byte[])newImage.Clone();
 
    byte[] ReadAvatar(MagPass p) => MagPort.GetAvatarImage(p.data, p.header, p.manifest);
 
    // 1. Change in memory only: the file must not change yet
    MagPort.SetAvatar(newImage, avatarPass);
    Check("SetAvatar: does not touch the file", File.ReadAllBytes(avatarPath).SequenceEqual(avatarFileBytes));
    Check("SetAvatar: changes the avatar ID to 1", MagPort.GetAvatarId(avatarPass) == "1");
 
    // 2. The game reuses its own array: the pending copy must not change
    Array.Clear(newImage, 0, newImage.Length);
 
    // 3. Save and load it back
    MagPort.SaveMagPass(avatarPath, avatarPass);
    MagPass reloadedPass = MagPort.LoadMagPass(avatarPath);
    Check("SetAvatar: new image survives save and load", ReadAvatar(reloadedPass).SequenceEqual(expectedImage));
    Check("SetAvatar: avatar ID survives save and load", MagPort.GetAvatarId(reloadedPass) == "1");
    Check("SetAvatar: pendingData is empty after saving", avatarPass.pendingData.Count == 0);
 
    // Game data = the data section without the old 77 B avatar (1,480 - 77 = 1,403 B)
    byte[] avatarSavedBytes = File.ReadAllBytes(avatarPath);
    Check("SetAvatar: game data survives", avatarSavedBytes.TakeLast(1403).SequenceEqual(avatarFileBytes.TakeLast(1403)));
 
    JObject slot1 = (JObject)reloadedPass.manifest["games"]!["me.junesaturn.theswordcinema"]!["entries"]![0]!;
    Check("SetAvatar: slot1 moves right after the new image", (long)slot1["offset"]! == 200);
    Check("SetAvatar: slot1 can still be read", MagPortCore.ReadEntryData(reloadedPass.data, reloadedPass.header, slot1).Length == 41);
 
    // 4. Saving again without changes must give the same file
    MagPort.SaveMagPass(avatarPath, avatarPass);
    Check("SetAvatar: can save again", File.ReadAllBytes(avatarPath).SequenceEqual(avatarSavedBytes));
 
    // 5. A pass without an avatar can get one
    string noAvatarPath = Path.Combine(avatarDir, "NoAvatar.magpass");
    avatarPass.manifest["profile"]!["public"]!["avatar"]!["image"] = null;
    avatarPass.manifest["profile"]!["public"]!["avatar"]!["id"] = 0;
    MagPort.SaveMagPass(noAvatarPath, avatarPass);
    MagPass noAvatarPass = MagPort.LoadMagPass(noAvatarPath);
    MagPort.SetAvatar(expectedImage, noAvatarPass);
    MagPort.SaveMagPass(noAvatarPath, noAvatarPass);
    Check("SetAvatar: works on a pass without an avatar", ReadAvatar(MagPort.LoadMagPass(noAvatarPath)).SequenceEqual(expectedImage));
 
    // 6. A damaged avatar can be replaced
    string damagedPath = Path.Combine(avatarDir, "Damaged.magpass");
    byte[] damagedBytes = (byte[])avatarFileBytes.Clone();
    damagedBytes[damagedBytes.Length - 1480] ^= 0xFF;   // first byte of the avatar
    File.WriteAllBytes(damagedPath, damagedBytes);
    MagPass damagedPass = MagPort.LoadMagPass(damagedPath);
    MagPort.SetAvatar(expectedImage, damagedPass);
    MagPort.SaveMagPass(damagedPath, damagedPass);
    Check("SetAvatar: replaces a damaged avatar", ReadAvatar(MagPort.LoadMagPass(damagedPath)).SequenceEqual(expectedImage));
 
    // 7. Refused images
    Check("SetAvatar: refuses null", Throws(() => MagPort.SetAvatar(null!, avatarPass)));
    Check("SetAvatar: refuses an empty image", Throws(() => MagPort.SetAvatar(new byte[0], avatarPass)));
}
finally
{
    Directory.Delete(avatarDir, true);
}

// 12. SaveGameData (standalone .dat + MagPass, on a copy in a temporary folder)
string gameDir = Path.Combine(Path.GetTempPath(), "MagPortTester_" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(gameDir);
 
try
{
    const string tscKey = "me.junesaturn.theswordcinema";
    const string maKey = "me.junesaturn.arcademagique";
 
    string gamePath = Path.Combine(gameDir, "June.magpass");
    File.Copy(Path.Combine("..", "..", "..", "fixtures", "June.magpass"), gamePath);
    byte[] gameFileBytes = File.ReadAllBytes(gamePath);
    MagPass originalPass = MagPort.LoadMagPass(gamePath);
    MagPass gamePass = MagPort.LoadMagPass(gamePath);
 
    // Read one entry of one game; null if the manifest has no such path
    byte[]? ReadGame(MagPass p, string gameKey, string path)
    {
        JArray entries = (JArray)p.manifest["games"]![gameKey]!["entries"]!;
        JObject? entry = entries.Cast<JObject>().FirstOrDefault(e => (string?)e["path"] == path);
        return entry == null ? null : MagPortCore.ReadEntryData(p.data, p.header, entry);
    }
 
    int CountEntries(MagPass p, string gameKey) => ((JArray)p.manifest["games"]![gameKey]!["entries"]!).Count;
 
    // The folder does not exist yet: SaveGameData must create it
    string datFolder = Path.Combine(gameDir, "TSC");
    string slot1Path = Path.Combine(datFolder, "slot1.dat");
    MagPort.thisGameKey = tscKey;
    MagPort.gameDataFolder = datFolder;
    MagPort.alwaysSaveMagPass = false;
 
    // 1. Change an existing slot: the .dat is written right away, the MagPass is not
    byte[] newSlot1 = System.Text.Encoding.UTF8.GetBytes("Nicole: chapter 7, HP 100, a longer save than the old one");
    byte[] expectedSlot1 = (byte[])newSlot1.Clone();
    MagPort.SaveGameData(gamePass, "slot1.dat", newSlot1);
    Check("SaveGameData: writes the standalone .dat", File.Exists(slot1Path) && File.ReadAllBytes(slot1Path).SequenceEqual(expectedSlot1));
    Check("SaveGameData: does not touch the MagPass file", File.ReadAllBytes(gamePath).SequenceEqual(gameFileBytes));
 
    // 2. The game reuses its own array: the pending copy must not change
    Array.Clear(newSlot1, 0, newSlot1.Length);
 
    // 3. Add a new slot, and change settings.dat (Magic Arcade has a settings.dat too)
    byte[] newSlot4 = System.Text.Encoding.UTF8.GetBytes("Nicole: new slot");
    byte[] newSettings = System.Text.Encoding.UTF8.GetBytes("volume=30");
    MagPort.SaveGameData(gamePass, "slot4.dat", newSlot4);
    MagPort.SaveGameData(gamePass, "settings.dat", newSettings);
 
    // 4. Save and load it back
    MagPort.SaveMagPass(gamePath, gamePass);
    MagPass reloadedGame = MagPort.LoadMagPass(gamePath);
    Check("SaveGameData: changed slot1 survives save and load", expectedSlot1.SequenceEqual(ReadGame(reloadedGame, tscKey, "slot1.dat") ?? new byte[0]));
    Check("SaveGameData: new slot4 survives save and load", newSlot4.SequenceEqual(ReadGame(reloadedGame, tscKey, "slot4.dat") ?? new byte[0]));
    Check("SaveGameData: changed settings survive save and load", newSettings.SequenceEqual(ReadGame(reloadedGame, tscKey, "settings.dat") ?? new byte[0]));
    Check("SaveGameData: pendingData is empty after saving", gamePass.pendingData.Count == 0);
 
    // 5. Everything else must stay the same
    foreach (string path in new[] { "slot2.dat", "slot3.dat", "autosave.dat", "autobackup.dat" })
    {
        Check($"SaveGameData: {path} stays the same", ReadGame(originalPass, tscKey, path)!.SequenceEqual(ReadGame(reloadedGame, tscKey, path)!));
    }
    foreach (string path in new[] { "save-common.dat", "save-cpp.dat", "save-web.dat", "save-gml.dat", "settings.dat" })
    {
        Check($"SaveGameData: other game's {path} stays the same", ReadGame(originalPass, maKey, path)!.SequenceEqual(ReadGame(reloadedGame, maKey, path)!));
    }
    Check("SaveGameData: only slot4 was added", CountEntries(reloadedGame, tscKey) == 7 && CountEntries(reloadedGame, maKey) == 5);
 
    // 6. Saving the same new slot twice must not list it twice
    MagPort.SaveGameData(gamePass, "slot5.dat", newSlot4);
    MagPort.SaveGameData(gamePass, "slot5.dat", expectedSlot1);
    MagPort.SaveMagPass(gamePath, gamePass);
    reloadedGame = MagPort.LoadMagPass(gamePath);
    Check("SaveGameData: the last save wins", expectedSlot1.SequenceEqual(ReadGame(reloadedGame, tscKey, "slot5.dat") ?? new byte[0]));
    Check("SaveGameData: slot5 is listed once", CountEntries(reloadedGame, tscKey) == 8);
 
    // 7. A path with a subfolder works too
    MagPort.SaveGameData(gamePass, "saves/slot6.dat", newSlot4);
    Check("SaveGameData: creates a subfolder", File.Exists(Path.Combine(datFolder, "saves", "slot6.dat")));
 
    // 8. alwaysSaveMagPass: one call updates both files
    MagPort.alwaysSaveMagPass = true;
    MagPort.SaveGameData(gamePass, "slot1.dat", newSlot4);
    reloadedGame = MagPort.LoadMagPass(gamePath);
    Check("SaveGameData: alwaysSaveMagPass updates the .dat", File.ReadAllBytes(slot1Path).SequenceEqual(newSlot4));
    Check("SaveGameData: alwaysSaveMagPass updates the MagPass", newSlot4.SequenceEqual(ReadGame(reloadedGame, tscKey, "slot1.dat") ?? new byte[0]));
    Check("SaveGameData: alwaysSaveMagPass leaves nothing pending", gamePass.pendingData.Count == 0);
    MagPort.alwaysSaveMagPass = false;
 
    // 9. Refused calls must write nothing and leave nothing pending
    byte[] slot1Before = File.ReadAllBytes(slot1Path);
    Check("SaveGameData: refuses null data", Throws(() => MagPort.SaveGameData(gamePass, "slot1.dat", null!)));
    Check("SaveGameData: refuses empty data", Throws(() => MagPort.SaveGameData(gamePass, "slot1.dat", new byte[0])));
    Check("SaveGameData: refuses a null path", Throws(() => MagPort.SaveGameData(gamePass, null!, newSettings)));
    Check("SaveGameData: refuses an empty path", Throws(() => MagPort.SaveGameData(gamePass, "", newSettings)));
 
    MagPort.gameDataFolder = null;
    Check("SaveGameData: refuses when gameDataFolder is not set", Throws(() => MagPort.SaveGameData(gamePass, "slot1.dat", newSettings)));
    MagPort.gameDataFolder = datFolder;
 
    MagPort.thisGameKey = "me.junesaturn.notinthispass";
    Check("SaveGameData: refuses a game that is not in the pass", Throws(() => MagPort.SaveGameData(gamePass, "slot1.dat", newSettings)));
 
    MagPort.thisGameKey = null;
    Check("SaveGameData: refuses when thisGameKey is not set", Throws(() => MagPort.SaveGameData(gamePass, "slot1.dat", newSettings)));
    Check("SaveGameData: refused calls leave nothing pending", gamePass.pendingData.Count == 0);
    Check("SaveGameData: refused calls keep the .dat", File.ReadAllBytes(slot1Path).SequenceEqual(slot1Before));
}
finally
{
    MagPort.thisGameKey = null;
    MagPort.gameDataFolder = null;
    MagPort.alwaysSaveMagPass = false;
    Directory.Delete(gameDir, true);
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