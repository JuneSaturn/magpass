/*--------------------------------------------------------------------------------------------

                        \ | /
    —————————————————     ⩛  —
        ————————————— ———————  —
            —————————      ||
    
    MAGPORT LIBRARY: UNICORN (English comments)
    MagPass.cs

    MagPass v0.1
    by June Sugg

    Last updated on December 17, 2026

--------------------------------------------------------------------------------------------*/

// MagPass class to represent the MagPass file structure
public class MagPass
{
    string filePath;
    string name;
    string avatar;
    string version;
    public uint length;

    struct PrivacyInfo
    {
        string lastName;
        string firstName;
        string dateOfBirth;
        
    }

    // Constructor
    MagPass(string filePath, string name, string avatar, string version)
    {
        this.filePath = filePath;
        this.name = name;
        this.avatar = avatar;
        this.version = version;
    }
}