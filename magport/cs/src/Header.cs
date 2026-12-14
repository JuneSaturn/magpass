/*--------------------------------------------------------------------------------------------

                        \ | /
    —————————————————     ⩛  —
        ————————————— ———————  —
            —————————      ||

    MAGPORT LIBRARY: UNICORN (English comments)
    Header.cs

    MagPass v0.1
    by June Sugg

--------------------------------------------------------------------------------------------*/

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