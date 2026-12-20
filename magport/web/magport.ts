/*--------------------------------------------------------------------------------------------

                        \ | /
    —————————————————     ⩛  —
        ————————————— ———————  —
            —————————      ||
    
    MAGPORT LIBRARY: WEB (English comments)
    magport.ts

    MagPass v0.1
    by June Sugg

    Last updated on December 20, 2026

--------------------------------------------------------------------------------------------*/

import MagPass from "./magpass"

//--------------------------------------------------------------------------------------------

// Namespace-like object to handle MagPass file operations
export const MagPort = {

    //----------------------------------------------------------------------------------------
    // MagPort
    //----------------------------------------------------------------------------------------

    // loggedInMagPasses[0] is the 1P (index 0 = player 1, index 1 = player 2, null = empty)
    loggedInMagPasses: [] as MagPass[],
    
    saveMagPass() {

    },

    saveGame() {

    },

    loadMagPass() {

    },

    loadGame() {

    },

    //----------------------------------------------------------------------------------------

    setName(magpass: MagPass, newName: string) {
        magpass.set("NAME", newName);
    },

    getName(magpass: MagPass) {
        return magpass.get("NAME");
    },

    setAvatar(magpass: MagPass, newAvatar: string) {
        magpass.set("AVATAR", newAvatar);
    },

    getAvatar(magpass: MagPass) {
        return magpass.get("AVATAR");
    },

    //----------------------------------------------------------------------------------------

    issueNewMagPass() {

    },

    duplicateMagPass() {

    },


    
    //----------------------------------------------------------------------------------------
    // MagPort Core
    //----------------------------------------------------------------------------------------

    readHeader() {
    
    },

    writeHeader() {

    },

    readManifest() {
        
    },

    parseManifest() {

    },

    readEntryData() {
        
    },

    appendEntry() {

    },

    constructDataSection() {

    },

    pack() {

    },

    calculateCRC32() {

    }

}