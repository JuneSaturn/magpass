/*--------------------------------------------------------------------------------------------------------------------------------------------------

                        \ | /
    —————————————————     ⩛  —
        ————————————— ———————  —
            —————————      ||
    
    MAGPORT LIBRARY: UNICORN (English comments)
    MagPort.cs

    MagPass for Unity & .NET v0.1
    by June Sugg

    Last updated on December 23, 2026

--------------------------------------------------------------------------------------------------------------------------------------------------*/

using System;
using System.IO;
using System.Linq;
using System.Globalization;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

//--------------------------------------------------------------------------------------------------------------------------------------------------

/// <summary>
/// Class for handling MagPass file operations
/// </summary>
public static class MagPort
{
    // loggedInMagPasses[0] is the 1P (index 0 = player 1, index 1 = player 2, null = empty)
    public static MagPass?[] loggedInMagPasses = new MagPass?[4];
    
    // This is the key for your game that distinguishes it from other games
    public static string? thisGameKey = null; // e.g. "com.developer.gamename"

    /// <summary>
    /// Update the MagPass automatically every time game data is saved,
    /// which means MagPort.SaveMagPass() is executed whenever MagPort.SaveGameData() is called.
    /// This may cause delays if the MagPass or the game data is large. Not recommended for games that use autosave.
    /// </summary>
    public static bool alwaysSaveMagPass = false;

    // 
    public static string? gameDataFolder = null; // e.g. Application.persistentDataPath

    //----------------------------------------------------------------------------------------------------------------------------------------------

    /// <summary>
    /// Save an entire .magpass file
    /// </summary>
    /// <param name="filePath">Path where a .magpass file exists</param>
    /// <param name="magPass">MagPass object</param>
    public static void SaveMagPass(string filePath, MagPass magPass)
    {
        JObject manifestCopied = (JObject)magPass.manifest.DeepClone();

        byte[] dataSection = MagPortCore.ConstructDataSection(manifestCopied, magPass.data, magPass.header, magPass.pendingData);
        byte[] packedMagPass = MagPortCore.Pack(manifestCopied, dataSection);

        // Save the packed file
        MagPortCore.SaveFileSafely(filePath, packedMagPass);

        // Update the MagPass object to match the saved file
        magPass.data = packedMagPass;
        magPass.header = MagPortCore.ReadHeader(packedMagPass);
        magPass.manifest = manifestCopied;

        // Clear the pending data storage
        magPass.pendingData.Clear();
    }


    /// <summary>
    /// Save game data for a single game
    /// </summary>
    /// <param name="magPass">MagPass object</param>
    /// <param name="newGameDataPath">Path inside gameDataFolder and the MagPass (e.g. "savedata.dat")</param>
    /// <param name="newGameData">New game data to save or replace the current one with</param>
    public static void SaveGameData(MagPass magPass, string newGameDataPath, byte[] newGameData)
    {
        // Check if the new game data is null and then throw an exception
        if (newGameData == null || newGameData.Length == 0)
        {
            throw new ArgumentException($"{Interpol.RedNotice()} The game data to save is null or empty.");
        }

        // Check if the game key is null and then throw an exception
        if (thisGameKey == null) {
            throw new ArgumentException($"{Interpol.RedNotice()} Cannot find this game's key.");
        }

        // Check if the path to save file is null or empty
        if (string.IsNullOrEmpty(newGameDataPath))
        {
            throw new ArgumentException($"{Interpol.RedNotice()} The game data path is null or empty.");
        }

        // Check if gameDataFolder is null or empty
        if (string.IsNullOrEmpty(gameDataFolder))
        {
            throw new ArgumentException($"{Interpol.RedNotice()} gameDataFolder is not set.");
        }
        
        // Check if this game exists in the MagPass
        if (magPass.manifest["games"]![thisGameKey] == null)
        {
            throw new ArgumentException($"{Interpol.RedNotice()} This game is not in the MagPass.");
        }

        // Create a standalone save file
        string standalonePath = Path.Combine(gameDataFolder, newGameDataPath);
        Directory.CreateDirectory(Path.GetDirectoryName(standalonePath)!);
        MagPortCore.SaveFileSafely(standalonePath, newGameData);

        // Copy newGameData to the pending data storage in the magPass object
        magPass.pendingData[(thisGameKey, newGameDataPath)] = (byte[])newGameData.Clone();

        // Get the entries of this game from the manifest
        JArray entries = (JArray)magPass.manifest["games"]![thisGameKey]!["entries"]!;

        // Explore the entries with foreach to find an entry of the same name as newGameDataPath
        bool isRecentEntryFound = false;
        foreach (JObject entry in entries)
        {
            if (entry["path"]?.ToString() == newGameDataPath)
            {   
                isRecentEntryFound = true;
            }
        }
        
        // If another entry that has the same name doesn't exist
        if (isRecentEntryFound == false)
        {
            // Add new entry field
            entries.Add(new JObject
                {
                    ["path"] = newGameDataPath
                }
            );
        }

        // The workflow of SaveGameData() normally ends here. The new game data is kept in the pending data storage
        // (a dictionary in the MagPass object), and a standalone save file is written to gameDataFolder.
        // If alwaysSaveMagPass is true, however, the pending data is saved to the MagPass right away
        if (alwaysSaveMagPass)
        {
            SaveMagPass(magPass.filePath, magPass);
        }
    }

    //----------------------------------------------------------------------------------------------------------------------------------------------

    /// <summary>
    /// Load a local MagPass file and get it ready to read
    /// </summary>
    public static MagPass LoadMagPass(string filePath)
    {
        // 1. Load the .magpass file into a byte array
        byte[] data = File.ReadAllBytes(filePath);

        // 2. Create a header object from the data
        Header header = MagPortCore.ReadHeader(data);

        // 3. Extract the manifest from the data and header and parse it into a JObject
        JObject manifest = MagPortCore.ParseManifest(MagPortCore.ReadManifest(data, header));
        
        MagPass loadedMagPass = new MagPass(filePath, data, header, manifest);

        return loadedMagPass;
    }


    /// <summary>
    /// Load game data for a single game
    /// </summary>
    public static void LoadGameData(string gameDataFormat, byte[] newGameData, MagPass magPass)
    {

    }

    //----------------------------------------------------------------------------------------------------------------------------------------------

    /// <summary>
    /// Set the display name of a MagPass
    /// </summary>
    /// <param name="newName">New name to replace the current one with</param>
    /// <param name="magPass">MagPass object</param>
    public static void SetName(string newName, MagPass magPass)
    {
        // Check if the new name is null and then throw an exception
        if (newName == null)
        {
            throw new ArgumentException($"{Interpol.RedNotice()} The new name is null.");
        }

        // Trim the edge of newName
        newName = newName.Trim();

        // If the new name contains any control char, it must be refused
        if (newName.Any(char.IsControl))
        {
            throw new ArgumentException($"{Interpol.RedNotice()} The new name has some denied characters.");
        }

        // If the new name's length crossed the limit, it must be refused
        int nameLength = new StringInfo(newName).LengthInTextElements;
        if (nameLength < 1 || nameLength > 32)
        {
            throw new ArgumentException($"{Interpol.RedNotice()} The new name must be 1 to 32 characters long.");
        }

        magPass.manifest["profile"]!["public"]!["displayName"] = newName;
    }


    /// <summary>
    /// Get the display name of the current MagPass
    /// </summary>
    public static string GetName(MagPass magPass)
    {
        string name = "???";

        string? extractedName = (string?)magPass.manifest["profile"]?["public"]?["displayName"];

        if (extractedName != null)
        {
            name = extractedName;
        }

        return name;
    }


    //----------------------------------------------------------------------------------------------------------------------------------------------

    /// <summary>
    /// Set the avatar of the current MagPass
    /// </summary>
    /// <param name="newAvatarImage">New avatar image to replace the current one with</param>
    /// <param name="magPass">MagPass object</param>
    public static void SetAvatar(byte[] newAvatarImage, MagPass magPass)
    {
        // Check if the new avatar image is null and then throw an exception
        if (newAvatarImage == null || newAvatarImage.Length == 0)
        {
            throw new ArgumentException($"{Interpol.RedNotice()} The selected image is null.");
        }

        // Copy newAvatarImage to the pending data storage in the magPass object
        magPass.pendingData[("profile", "avatar.png")] = (byte[])newAvatarImage.Clone();

        // Edit the profile manifest to incorporate the new avatar image
        magPass.manifest["profile"]!["public"]!["avatar"]!["image"] = new JObject
        {
            ["path"] = "avatar.png",
        };

        // Change the avatar ID to 1
        magPass.manifest["profile"]!["public"]!["avatar"]!["id"] = 1;

    }


    /// <summary>
    /// Get the avatar image of the current MagPass
    /// </summary>
    public static byte[] GetAvatarImage(byte[] data, Header h, JObject manifest)
    {
        byte[] avatar;
        
        JObject extractedPath = (JObject)manifest["profile"]!["public"]!["avatar"]!["image"]!;
        avatar = MagPortCore.ReadEntryData(data, h, extractedPath);

        return avatar;
    }


    /// <summary>
    /// Get the avatar ID of the current MagPass
    /// </summary>
    public static string GetAvatarId(MagPass magPass)
    {
        string avatarId = "???";
        string? extractedAvatarId = (string?)magPass.manifest["profile"]?["public"]?["avatar"]?["id"];

        if (extractedAvatarId != null)
        {
            avatarId = extractedAvatarId;
        }

        return avatarId;
    }

    //----------------------------------------------------------------------------------------------------------------------------------------------

    /// <summary>
    /// Issue a new MagPass file
    /// </summary>
    public static void IssueNewMagPass(string filePath, string name, byte[] avatar, string version)
    {
        byte[] avatarImage = (byte[])avatar.Clone();

        //File.WriteAllBytes(filePath, data);
        // MagPortCore.
        // MagPortCore.Pack();

        throw new NotImplementedException();
    }

    //----------------------------------------------------------------------------------------------------------------------------------------------

    /// <summary>
    /// Duplicate a MagPass file
    /// </summary>
    /// <param name="originalFilePath"></param>
    /// <param name="duplicateFilePath"></param>
    public static void DuplicateMagPass(string originalFilePath, string duplicateFilePath)
    {
        // Load the original MagPass file
        byte[] data = File.ReadAllBytes(originalFilePath);

        // Save the duplicate MagPass file
        File.WriteAllBytes(duplicateFilePath, data);
    }

    //----------------------------------------------------------------------------------------------------------------------------------------------
}



public static class MagPortCore
{
    const int headerLength = 32;

    //----------------------------------------------------------------------------------------------------------------------------------------------

    /// <summary>
    /// Read the header and check that it is valid
    /// </summary>
    /// <param name="data">Entire .magpass file bytes</param>
    public static Header ReadHeader(byte[] data)
    {
        byte dataIdx = 0;

        if (data.Length < headerLength)
        {
            throw new ArgumentException($"{Interpol.RedNotice()} Data is too short to contain a valid header.");
        }


        // Check the magic number in the header
        // The magic number is "MAGPASS" followed by 0x1A
        byte[] magicNumber = new byte[] { 0x4D, 0x41, 0x47, 0x50, 0x41, 0x53, 0x53 };
        byte expectedTerminator = 0x1A;

        // "MAGPASS" in ASCII
        for (int i = 0; i < magicNumber.Length; i++)
        {
            if (data[dataIdx + i] != magicNumber[i])
            {
                throw new ArgumentException($"{Interpol.RedNotice()} Invalid header signature.");
            }
        }

        // 0x1A terminator
        if (data[dataIdx + 7] != expectedTerminator)
        {
            throw new ArgumentException($"{Interpol.RedNotice()} Invalid header terminator.");
        }

        // Debug output
        Console.WriteLine($"Signature detected");


        // Check the version number in the header
        // Move to byte 8
        dataIdx = 8;

        // Check the major version number; 0 is the only supported version in this release
        ushort majorVer = (ushort)(data[dataIdx] | data[dataIdx + 1] << 8);
        const ushort SupportedMajorVer = 0;
        if (majorVer > SupportedMajorVer)
        {
            throw new ArgumentException($"{Interpol.RedNotice()} Unsupported MagPass version detected.");
        }

        // Any minor version is accepted
        ushort minorVer = (ushort)(data[dataIdx + 2] | data[dataIdx + 3] << 8);

        // Debug output
        string version = $"{majorVer}.{minorVer}";
        Console.WriteLine($"This MagPass version detected: {version}");


        // Check the flags in the header; 0 is default in this version
        // Move to byte 12
        dataIdx = 12;

        // Check the flags; 0 is the only supported flag in this release
        for (int i = 0; i < 4; i++)
        {
            if (data[dataIdx + i] != 0x00)
            {
                Console.WriteLine($"{Interpol.BlueNotice()} Unsupported flag detected.");
            }
        }


        // Check the length of the manifest in the header
        // Move to byte 16
        dataIdx = 16;

        // Check the length of the manifest
        uint manifestLength = (uint)(data[dataIdx] | data[dataIdx + 1] << 8 | data[dataIdx + 2] << 16 | data[dataIdx + 3] << 24);

        // Cast to long to ensure the addition is done in long arithmetic to prevent overflow
        if (manifestLength + (long)headerLength > data.Length)
        {
            throw new ArgumentException($"{Interpol.RedNotice()} The length of the manifest in header is larger than the actual data length.");
        }


        //------------------------------------------------------------------------------------------------------------------------------------------
        // Check the CRC32 checksum in the header
        //------------------------------------------------------------------------------------------------------------------------------------------
        // Move to byte 20
        dataIdx = 20;

        uint crc32 = (uint)(data[dataIdx] | data[dataIdx + 1] << 8 | data[dataIdx + 2] << 16 | data[dataIdx + 3] << 24);


        //------------------------------------------------------------------------------------------------------------------------------------------
        // Check the reserved area in the header
        //------------------------------------------------------------------------------------------------------------------------------------------
        // Move to byte 24
        dataIdx = 24;

        for (int i = 0; i < 8; i++)
        {
            if (data[dataIdx + i] != 0x00)
            {
                Console.WriteLine($"{Interpol.BlueNotice()} Reserved area in header is not zeroed.");
            }
        }


        return new Header(version, manifestLength, crc32);
    }

    //----------------------------------------------------------------------------------------------------------------------------------------------

    /// <summary>
    /// Write the header of MagPass
    /// </summary>
    public static byte[] WriteHeader(uint manifestLength, uint crc32)
    {
        // Initialize the header buffer
        byte[] header = new byte[headerLength];

        // Write the magic number; The magic number is "MAGPASS" followed by 0x1A (terminator)
        byte[] magicNumber = new byte[] { 0x4D, 0x41, 0x47, 0x50, 0x41, 0x53, 0x53 };
        byte terminator = 0x1A;

        // "MAGPASS" and "1A" to header
        for (int i = 0; i < magicNumber.Length; i++)
        {
            header[i] = magicNumber[i];
        }
        header[7] = terminator;

        // Write the version
        // Major
        header[8] = 0x00;
        header[9] = 0x00;

        // Minor
        header[10] = 0x01;
        header[11] = 0x00;

        // Write the flags
        // Nothing to write: flags are all 0 in v0.1 (already zeroed by new byte[32])

        // Write the length of the manifest
        header[16] = (byte)(manifestLength & 0xFF); // Keep only the rightmost (lowest) byte
        for (int i = 0; i < 3; i++)
        {
            // Shift the next byte down and store it
            header[17 + i] = (byte)((manifestLength >> 8 * (i + 1)));
        }

        // Write CRC-32
        header[20] = (byte)(crc32 & 0xFF); // Keep only the rightmost (lowest) byte
        for (int i = 0; i < 3; i++)
        {
            // Shift the next byte down and store it
            header[21 + i] = (byte)((crc32 >> 8 * (i + 1)));
        }

        // Write the reserved space
        // Reserved bytes must be 0 (already zeroed by new byte[32])

        return header;
    }

    //----------------------------------------------------------------------------------------------------------------------------------------------

    /// <summary>
    /// Check the manifest CRC-32 and decode it as a UTF-8 string
    /// </summary>
    /// <param name="data"></param>
    /// <param name="h">Header from ReadHeader</param>
    public static string ReadManifest(byte[] data, Header h)
    {
        uint crc32;
        crc32 = CalculateCRC32(data, headerLength, (int)h.manifestLength);

        // Check if crc32 equals crc32Checksum from the header
        if (crc32 == h.crc32Checksum)
        {
            return Encoding.UTF8.GetString(data, 32, (int)h.manifestLength);
        }
        else
        {
            throw new ArgumentException($"{Interpol.RedNotice()} Manifest CRC-32 does not match the header.");
        }
    }

    //----------------------------------------------------------------------------------------------------------------------------------------------

    /// <summary>
    /// Parse the manifest JSON and check the required keys
    /// </summary>
    public static JObject ParseManifest(string text)
    {
        JObject j;

        // Parse the manifest text into a JSON object.
        try
        {
            j = JObject.Parse(text);
        }
        catch (JsonReaderException e)
        {
            throw new ArgumentException($"{Interpol.RedNotice()} JSON Reader Exception ({e.Message})");
        }

        string[] requiredKeys = { "pass", "profile", "games" };
        foreach (string key in requiredKeys)
        {
            if (j[key] == null)
            {
                throw new ArgumentException($"{Interpol.RedNotice()} Missing required key: {key}");
            }
        }


        return j;
    }

    //----------------------------------------------------------------------------------------------------------------------------------------------

    /// <summary>
    /// Read offset, size, and CRC-32(crc32) from entry to load actual data
    /// </summary>
    /// <param name="data">Entire .magpass file bytes</param>
    /// <param name="h">Header from ReadHeader</param>
    /// <param name="entry">A single entry object from the manifest</param>
    public static byte[] ReadEntryData(byte[] data, Header h, JObject entry)
    {
        // Get values from the entry
        long offset;
        int size;
        string crcToCompare;

        if (entry["offset"] != null && entry["size"] != null && entry["crc32"] != null)
        {
            offset = (long)entry["offset"]!;
            size = (int)entry["size"]!;
            crcToCompare = (string)entry["crc32"]!;
        }
        else
        {
            throw new ArgumentException($"{Interpol.RedNotice()} Entry is missing offset, size, or crc32.");
        }

        long start = headerLength + h.manifestLength + offset;

        // Make sure the entry stays inside the file
        if ((start + (long)size) > data.Length)
        {
            throw new ArgumentException($"{Interpol.RedNotice()} Entry data goes past the end of the file.");
        }

        // Copy data to the byte array result
        byte[] result = new byte[size];
        for (long i = 0; i < size; i++)
        {
            result[i] = data[start + i];
        }

        // Calculate CRC32 and verify it
        uint crc32 = CalculateCRC32(data, (int)start, (int)(size));
        if (crc32.ToString("X8") != crcToCompare)
        {
            throw new ArgumentException($"{Interpol.RedNotice()} Invalid CRC-32 result.");
        }

        return result;
    }

    //----------------------------------------------------------------------------------------------------------------------------------------------

    /// <summary>
    /// Append entry data to construct a data section
    /// </summary>
    public static JObject AppendEntry(MemoryStream dataSection, string path, byte[] data)
    {
        long offset = dataSection.Length;

        dataSection.Write(data, 0, data.Length);

        var entry = new JObject
        {
            ["path"] = path,
            ["offset"] = offset,
            ["size"] = data.Length,
            ["crc32"] = CalculateCRC32(data, 0, data.Length).ToString("X8"),
        };

        return entry;
    }

    //----------------------------------------------------------------------------------------------------------------------------------------------

    /// <summary>
    /// Construct the data section by appending all entry data
    /// </summary>
    /// <param name="manifest">Manifest to update in place with new offsets and CRCs. Pass a deep copy to keep the original</param>
    /// <param name="data">Entire .magpass file bytes</param>
    /// <param name="h">Header from ReadHeader</param>
    public static byte[] ConstructDataSection(JObject manifest, byte[] data, Header h, Dictionary<(string, string), byte[]> pendingData)
    {
        //------------------------------------------------------------------------------------------------------------------------------------------
        // SETUP
        //------------------------------------------------------------------------------------------------------------------------------------------
        // New MemoryStream to append entries
        var ms = new MemoryStream();

        /*
        profile {} <---------------------------------------- manifest["profile"]
            public: {}
                avatar: {}
                    image: { avatar.png } <----------------- one entry object, no array
        games {} <------------------------------------------ manifest["games"]
            com.thedeveloper.snake: <----------------------- game keys vary per file
                entries: [ slot1.dat, slot2.dat, ... ]
            com.thedeveloper.sudoku:
                entries: [ save-common.dat, ... ]

        * {} = JObject ("key: value" pairs)   [] = JArray (list)
        * See fixtures/structure.txt (repo root) for the full manifest structure
        */


        //------------------------------------------------------------------------------------------------------------------------------------------
        // HANDLE THE PROFILE
        // * "profile": where the avatar image is stored
        //------------------------------------------------------------------------------------------------------------------------------------------
        // Cast this to JObject explicitly because the indexer (manifest[...]) returns JToken that could be any JSON value.
        // It won't compile without the cast
        JObject profileManifest = (JObject)manifest["profile"]!;

        // If the avatar image is null, there is no image in the data. Otherwise avatarImgEntry holds it as JObject
        if (profileManifest["public"]!["avatar"]!["image"] is JObject avatarImgEntry)
        {
            byte[] avatarBytes;

            // If the pending data storage of the MagPass has an avatar image, use this
            if (pendingData.ContainsKey(("profile", "avatar.png")))
            {
                // Read the avatar data from pendingData (pending data storage)
                avatarBytes = pendingData[("profile", "avatar.png")];
            }
            else
            {
                // Read the avatar data directly
                avatarBytes = ReadEntryData(data, h, avatarImgEntry);
            }

            // Update the avatar image
            profileManifest["public"]!["avatar"]!["image"] = AppendEntry(ms, (string)avatarImgEntry["path"]!, avatarBytes);
        }

        //------------------------------------------------------------------------------------------------------------------------------------------
        // HANDLE THE GAME LIST
        // * "games": where the game data is stored
        //------------------------------------------------------------------------------------------------------------------------------------------
        // Same case as above
        JObject gamesManifest = (JObject)manifest["games"]!;

        // Loop once per game (2 in the example above: com.thedeveloper.snake, com.thedeveloper.sudoku)
        foreach (JProperty prop in gamesManifest.Properties())
        {
            // All entries of the current game (with old offsets)
            JArray oneGameEntries = (JArray)prop.Value["entries"]!;

            // newEntries keep offsets correct when data sizes change and later entries shift
            JArray newEntries = new JArray();

            foreach (JObject entry in oneGameEntries)
            {

                (string, string) key = (prop.Name, (string)entry["path"]!);
                byte[] extractedBytes;

                if (pendingData.ContainsKey(key))
                {
                    extractedBytes = pendingData[key];
                }
                else
                {
                    extractedBytes = MagPortCore.ReadEntryData(data, h, entry);
                }
                
                newEntries.Add(AppendEntry(ms, (string)entry["path"]!, extractedBytes));
            }
            // Update the game's entries
            prop.Value["entries"] = newEntries;
        }

        // MemoryStream to bytes
        byte[] dataSection = ms.ToArray();
        return dataSection;
    }

    //----------------------------------------------------------------------------------------------------------------------------------------------

    /// <summary>
    /// Pack an entire .magpass file, which consists of header, manifest and data section in order.
    /// Compute the manifest length and CRC-32 and write them into the header.
    /// </summary>
    /// <param name="manifest">Manifest to write</param>
    /// <param name="dataSection">Entry data</param>
    /// <returns>Entire .magpass file bytes</returns>
    public static byte[] Pack(JObject manifest, byte[] dataSection)
    {
        // Convert the JObject manifest into a byte array
        // 1. Object -> String | 2. String -> Bytes
        string manifestStr = manifest.ToString(Formatting.Indented);
        byte[] manifestBytes = Encoding.UTF8.GetBytes(manifestStr);

        // Calculate the CRC-32 of the manifest
        uint manifestLength = (uint)manifestBytes.Length;
        uint crc32 = CalculateCRC32(manifestBytes, 0, (int)manifestLength);

        // Create the header
        byte[] header = WriteHeader(manifestLength, crc32);

        // Initialize the necessary variables
        byte[] pack = new byte[header.Length + manifestBytes.Length + dataSection.Length];

        int manifestStart = header.Length;
        int dataStart = header.Length + manifestBytes.Length;

        // Copy to the pack array
        Array.Copy(header, 0, pack, 0, header.Length);
        Array.Copy(manifestBytes, 0, pack, manifestStart, manifestBytes.Length);
        Array.Copy(dataSection, 0, pack, dataStart, dataSection.Length);

        return pack;
    }

    //----------------------------------------------------------------------------------------------------------------------------------------------

    /// <summary>
    /// Save a file without the risk of corruption
    /// </summary>
    /// <param name="filePath">Path to the .magpass file</param>
    /// <param name="data">New file contents to save</param>
    public static void SaveFileSafely(string filePath, byte[] data)
    {
        string tempPath = filePath + ".tmp"; // ../../Example.magpass.tmp
        string backupPath = filePath + ".bak"; // ../../Example.magpass.bak

        try
        {
            // Use tempPath instead of filePath to ensure a safe save
            using (var fs = new FileStream(tempPath, FileMode.Create))
            {
                fs.Write(data, 0, data.Length);
                fs.Flush(true);
            }

            if (File.Exists(filePath))
            {
                // Replace the original file with the .tmp file and keep the original as .bak
                File.Replace(tempPath, filePath, backupPath);
            }
            else
            {
                File.Move(tempPath, filePath);
            }
        }
        catch (Exception e)
        {
            if (File.Exists(tempPath))
            {
                File.Delete(tempPath);
            }
            throw new IOException($"{Interpol.RedNotice()} Failed to save the file. ({e.Message})", e);
        }
    }

    //----------------------------------------------------------------------------------------------------------------------------------------------

    /// <summary>
    /// Calculate the CRC-32 (IEEE, same as zlib) of data[start .. start + length]
    /// </summary>
    public static uint CalculateCRC32(byte[] data, int start, int length)
    {
        // This is the initial CRC-32 value
        uint crc = 0xFFFFFFFF;

        for (int i = start; i < start + length; i++)
        {
            crc ^= data[i];

            for (int bit = 0; bit < 8; bit++)
            {
                if ((crc & 1) == 1) crc = (crc >> 1) ^ 0xEDB88320; // Shift and XOR
                else crc >>= 1; // Shift only
            }
        }

        // Apply the final XOR value (same as using "crc ^= 0xFFFFFFFF")
        return ~crc;
    }

    //----------------------------------------------------------------------------------------------------------------------------------------------

    public static string[] TokenizePath(string originalPath)
    {
        string[] result = { "" };
        return result;
    }
}