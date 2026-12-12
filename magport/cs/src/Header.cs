public struct Header
{
    public string version;
    public uint manifestLength;
    public uint crc32Checksum;

    public Header(string version, uint manifestLength, uint crc32Checksum)
    {
        this.version = version;
        this.manifestLength = manifestLength;
        this.crc32Checksum = crc32Checksum;
    }
}