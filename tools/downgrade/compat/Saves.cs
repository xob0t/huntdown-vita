using System.IO;
using UnityEngine;

// Huntdown's part of Saves (the kit's compat/Saves.cs): its folder on the PS Vita.
// Part of HuntCompat; see Compat2018.cs.
namespace HuntCompat
{
    public static partial class Saves
    {
        const string VitaFolder = "ux0:data/Huntdown";

        static partial void PortVitaFolder(ref string folder)
        {
            folder = VitaFolder;
        }
    }
}
