/*--------------------------------------------------------------------------------------------

                        \ | /
    —————————————————     ⩛  —
        ————————————— ———————  —
            —————————      ||
    
    MAGPORT LIBRARY: UNICORN (English comments)
    Interpol.cs

    MagPass for Unity & .NET v0.1
    by June Sugg

    Last updated on December 23, 2026

--------------------------------------------------------------------------------------------*/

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