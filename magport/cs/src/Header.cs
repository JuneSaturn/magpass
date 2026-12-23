/*--------------------------------------------------------------------------------------------------------------------------------------------------

                        \ | /
    —————————————————     ⩛  —
        ————————————— ———————  —
            —————————      ||
    
    MAGPORT LIBRARY: UNICORN (English comments)
    Header.cs

    MagPass for Unity & .NET v0.1
    by June Sugg

    Last updated on December 23, 2026

--------------------------------------------------------------------------------------------------------------------------------------------------*/

/// <summary>
/// Struct for holding the header read from a .magpass file
/// </summary>
public struct Header
{
    public string version;
    public uint manifestLength;
    public uint crc32Checksum;

    // Constructor
    public Header(string version, uint manifestLength, uint crc32Checksum)
    {
        this.version = version;
        this.manifestLength = manifestLength;
        this.crc32Checksum = crc32Checksum;
    }
}