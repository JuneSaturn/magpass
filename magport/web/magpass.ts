/*--------------------------------------------------------------------------------------------

                        \ | /
    —————————————————     ⩛  —
        ————————————— ———————  —
            —————————      ||
    
    MAGPORT LIBRARY: WEB (English comments)
    magpass.ts

    MagPass v0.1
    by June Sugg

    Last updated on December 20, 2026

--------------------------------------------------------------------------------------------*/

enum Gender {
  Female = "FEMALE",
  Male = "MALE",
  Other = "OTHER",
  DontSpecify = "DONTSPECIFY",
  Custom = "CUSTOM"
}

enum DateFormat {
  DMY = "DMY",
  MDY = "MDY",
  YMD = "YMD",
}

//--------------------------------------------------------------------------------------------

/// <summary>
/// MagPass class to represent the MagPass file structure
/// </summary>
export default class MagPass {
    public filePath: string = "";
    public name: string = ""
    public avatar: string = "";
    public version: string = "";
    public length: number = 0;

    // Privacy Info
    lastName: string = "";
    firstName: string = "";
    birthDate: string = "";
    solarBirthDate: boolean = true;
    gender: Gender = Gender.DontSpecify;
    genderCustom: string = "";
    regionCountry: string = "";
    regionSubdivision: string = "";
    regionLocality: string = "";

    // Settings
    languages: number[] = [];
    dateFormat: DateFormat = DateFormat.DMY;

    constructor(filePath: string, name: string, avatar: string, version: string)
    {
        this.filePath = filePath;
        this.name = name;
        this.avatar = avatar;
        this.version = version;
    }

    set(mode: string, newString?: string, newNumber?: number) {
        switch(mode) {
            case "name": case "NAME": case "Name":
                this.name = newString ?? "";
                break;
            case "avatar": case "AVATAR": case "Avatar":
                this.avatar = newString ?? "";
                break;
            default:
                break;
        }
    }

    get(mode: string) {
        switch(mode) {
            case "name": case "NAME": case "Name":
                return this.name;
            case "avatar": case "AVATAR": case "Avatar":
                return this.avatar;
            default:
                break;
        }
    }
}