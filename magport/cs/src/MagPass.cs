/*--------------------------------------------------------------------------------------------

                        \ | /
    —————————————————     ⩛  —
        ————————————— ———————  —
            —————————      ||
    
    MAGPORT LIBRARY: UNICORN (English comments)
    MagPass.cs

    MagPass for Unity & .NET v0.1
    by June Sugg

    Last updated on December 23, 2026

--------------------------------------------------------------------------------------------*/

using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

//--------------------------------------------------------------------------------------------

enum Gender
{
    Custom, DontSpecify, Female, Male, Other
}

enum DateFormat
{
    YMD, MDY, DMY

    /*
    [YMD]
    STANDARD: 2026-12-18
    JA_FULL1: 2026年12月18日 金曜日
    JA_FULL2: 2026/12/18（金）
    KO_FULL1: 2026년 12월 18일 금요일
    KO_FULL2: 2026. 12. 18. (금)
    LT_FULL1: 2026 m. gruodžio 18 d., penktadienis
    HU_FULL1: 2026. december 18., péntek
    HU_FULL2: 2026. 12. 18. (péntek)
    ZHCN_FULL1: 2026年12月18日 星期五
    
    [MDY]
    STANDARD: 12-18-2026
    EN: Friday, December 18, 2026
    ES: viernes, diciembre 18 de 2026

    [DMY]
    STANDARD: 18-12-2026
    DE: Freitag, 18. Dezember 2026
    EN: Friday, 18 December 2026
    ES: viernes, 18 de diciembre de 2026
    FR: Le vendredi 18 décembre 2026
    PT: sexta-feira, 18 de dezembro de 2026
    */
}

//--------------------------------------------------------------------------------------------

/// <summary>
/// MagPass class to represent a loaded file structure
/// </summary>
public class MagPass
{
    public string filePath;
    public byte[] data;
    public Header header;
    public JObject manifest;
    public Dictionary<(string, string), byte[]> pendingData = new Dictionary<(string, string), byte[]>();


    struct PrivacyInfo
    {
        string lastName;
        string firstName;
        string birthDate;
        bool solarBirthDate;

        Gender gender;
        string genderCustom;

        string regionCountry;
        string regionSubdivision;
        string regionLocality;
    }

    struct Settings
    {
        // language[0] = first language
        byte[] languages;

        // DMY, MDY or YMD
        DateFormat dateFormat;

    }

    //----------------------------------------------------------------------------------------

    /// <summary>
    /// Constructor
    /// </summary>
    /// <param name="filePath"></param>
    /// <param name="data"></param>
    /// <param name="header"></param>
    /// <param name="manifest"></param>
    public MagPass(string filePath, byte[] data, Header header, JObject manifest)
    {
        this.filePath = filePath;
        this.data = data;
        this.header = header;
        this.manifest = manifest;
    }
}