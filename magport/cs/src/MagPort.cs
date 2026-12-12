using System;
using System.IO;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;



// MagPass class to represent the MagPass file structure
class MagPass
{
    string filePath;
    string name;
    string avatar;
    string version;

    struct PrivacyInfo
    {
        string lastName;
        string firstName;
        string dateOfBirth;
        
    }

    MagPass(string filePath, string name, string avatar, string version)
    {
        this.filePath = filePath;
        this.name = name;
        this.avatar = avatar;
        this.version = version;
    }
}



// MagPort class to handle MagPass file operations
public static class MagPort
{
    /*
    public static void IssueNewMagPass(string filePath, string name, string avatar, string version)
    {
        MagPass newMagPass = new MagPass(filePath, name, avatar, version);
    }
    */



    /*
    public static void LoadMagPass(string filePath)
    {
        // Load the MagPass file into a byte array
        byte[] data = System.IO.File.ReadAllBytes(filePath);

        // Print the header information
        Console.WriteLine($"MagPass Name: {header.Name}");
        Console.WriteLine($"MagPass Version: {header.Version}");
    }
    */


    /*
    public static void SaveMagPass(string filePath, MagPass magPass)
    {
        byte[] data = new byte[MagPass.Length];
        System.IO.File.WriteAllBytes(filePath, data);
    }
    */



    public static void DuplicateMagPass(string originalFilePath, string duplicateFilePath)
    {
        // Load the original MagPass file
        byte[] data = System.IO.File.ReadAllBytes(originalFilePath);

        // Save the duplicate MagPass file
        System.IO.File.WriteAllBytes(duplicateFilePath, data);
    }



    /// <summary>
    /// Change the name of the MagPass.
    /// </summary>
    /// <param name="filePath"></param>
    /// <param name="newName"></param>
    public static void ChangeName(string filePath, string newName)
    {
        byte[] data = System.IO.File.ReadAllBytes(filePath);

        // Save the updated MagPass file
        System.IO.File.WriteAllBytes(filePath, data);
    }



    /// <summary>
    /// Change the avatar of the MagPass.
    /// </summary>
    /// <param name="filePath"></param>
    /// <param name="newAvatar"></param>
    public static void ChangeAvatar(string filePath, string newAvatar)
    {
        // Load the MagPass file into a byte array
        byte[] data = System.IO.File.ReadAllBytes(filePath);

        // Save the updated MagPass file
        System.IO.File.WriteAllBytes(filePath, data);
    }



    /// <summary>
    /// Read and verify if MagPass has a valid header 
    /// </summary>
    /// <param name="data">MagPass Data</param>
    public static Header ReadHeader(byte[] data)
    {
        byte dataIdx = 0;

        if (data.Length < 32)
        {
            throw new ArgumentException($"{Interpol.RedNotice()} Data is too short to contain a valid header.");
        }



        //------------------------------------------------------------------------------------
        // 1.
        // Check the magic number in the header
        //------------------------------------------------------------------------------------

        // The magic number is "MAGPASS" followed by 0x1A
        byte[] magicNumber = new byte[] { 0x4D, 0x41, 0x47, 0x50, 0x41, 0x53, 0x53 };
        byte expectedTerminator = 0x1A;

        // Step 1: "MAGPASS" in ASCII
        for (int i = 0; i < magicNumber.Length; i++)
        {
            if (data[dataIdx + i] != magicNumber[i])
            {
                throw new ArgumentException($"{Interpol.RedNotice()} Invalid header signature.");
            }
        }

        // Step 2: "1A" in ASCII
        if (data[dataIdx + 7] != expectedTerminator) 
        {
            throw new ArgumentException($"{Interpol.RedNotice()} Invalid header terminator.");
        }

        // Extra Step: Print the message
        Console.WriteLine($"Signature detected");



        //------------------------------------------------------------------------------------
        // 2.
        // Check the version number in the header
        //------------------------------------------------------------------------------------

        // Move the data index to the next byte
        dataIdx = 8;

        // Step 1: Check the major version number; 0 is the only supported version in this release
        ushort majorVer = (ushort)(data[dataIdx] | data[dataIdx + 1] << 8);
        const ushort SupportedMajorVer = 0;
        if (majorVer > SupportedMajorVer)
        {
            throw new ArgumentException($"{Interpol.RedNotice()} Unsupported MagPass version detected.");
        }

        // Step 2: Check the minor version number -> Skip for now, as we only support 1.1 in this release
        ushort minorVer = (ushort)(data[dataIdx + 2] | data[dataIdx + 3] << 8);
        /*
        if (data[dataIdx + 2] != 0x01)
        {
            throw new ArgumentException($"{Interpol.RedNotice()} Unsupported MagPass version detected.");
        }
        if (data[dataIdx + 3] != 0x01)
        {
            throw new ArgumentException($"{Interpol.RedNotice()} Unsupported MagPass version detected.");
        }
        */

        // Extra Step: Print the detected version number
        string version = $"{majorVer}.{minorVer}"; 
        Console.WriteLine($"This MagPass version detected: {version}");



        //------------------------------------------------------------------------------------
        // 3.
        // Check the flags in the header; 0 is default in this version
        //------------------------------------------------------------------------------------

        // Move the data index to the next byte
        dataIdx = 12;

        // Check the flags; 0 is the only supported flag in this release
        for (int i=0; i < 4; i++) {
            if (data[dataIdx + i] != 0x00)
            {
                Console.WriteLine($"{Interpol.BlueNotice()} Unsupported flag detected.");
            }
        }



        //------------------------------------------------------------------------------------
        // 4.
        // Check the length of the manifest in the header
        //------------------------------------------------------------------------------------

        // Move the data index to the next byte
        dataIdx = 16;

        // Check the length of the manifest
        uint manifestLength = (uint)(data[dataIdx] | data [dataIdx + 1] << 8 | data[dataIdx + 2] << 16 | data[dataIdx + 3] << 24);

        // Use L to ensure the addition is done in long arithmetic to prevent overflow
        if (manifestLength + 32L > data.Length)
        {
            throw new ArgumentException($"{Interpol.RedNotice()} The length of the manifest in header is larger than the actual data length.");
        }



        //------------------------------------------------------------------------------------
        // 5.
        // Check the CRC32 checksum in the header
        //------------------------------------------------------------------------------------

        // Move the data index to the next byte
        dataIdx = 20;

        uint crc32 = (uint)(data[dataIdx] | data[dataIdx + 1] << 8 | data[dataIdx + 2] << 16 | data[dataIdx + 3] << 24);



        //------------------------------------------------------------------------------------
        // 6.
        // Check the reserved area in the header
        //------------------------------------------------------------------------------------

        // Move the data index to the next byte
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



    public static string ReadManifest(byte[] data, Header h)
    {
        uint crcResult;
        crcResult = CalculateCRC32(data, 32, (int)h.manifestLength);

        // Check if crcResult equals to crc32Checksum from Header
        if (crcResult == h.crc32Checksum)
        {
            return System.Text.Encoding.UTF8.GetString(data, 32, (int)h.manifestLength);
        }
        else
        {
            throw new ArgumentException($"{Interpol.RedNotice()} Invalid CRC-32.");
        }
    }



    public static JObject ParseManifest(string text)
    {
        JObject j;

        // Parse the manifest text into a JSON object.
        try
        {
            j = JObject.Parse(text);
        }
        catch(JsonReaderException e)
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



    public static uint CalculateCRC32(byte[] data, int start, int length)
    {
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

        return ~crc;
    }
}



// Interpol class to provide error messages
public static class Interpol
{
    // Fatal error message
    public static string RedNotice()
    {
        return "\u001b[31m[!] RED NOTICE from INTERPOL: \u001b[0m";
    }

    // Informational message
    public static string BlueNotice()
    {
        return "\u001b[34m[i] BLUE NOTICE from INTERPOL: \u001b[0m";
    }
}