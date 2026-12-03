// Huntdown's Achievement enum (1..19) mapped to Steam API keys for HuntCompat.Trophies.Unlock.
// Both Steam and GOG builds route unlocks through GameData.UnlockAchievement(Achievement, uint),
// while GOG leaves GameData.achievements null and stubs Achievements without its achievementIDs
// array. Routing here handles both releases identically and keeps the game's inPercentage >= 100
// threshold (NormalMaxed, HardMaxed, BadassMaxed, and SecretsFound report partial progress < 100).
// Part of HuntCompat; see Compat2018.cs.
namespace HuntCompat
{
    public static class Achievements
    {
        static readonly string[] Keys =
        {
            "mercenary",
            "contractkiller",
            "assassin",
            "hunter",
            "noseforeastereggs",
            "playfetch",
            "icandobetter",
            "yippeekiyay",
            "slapshot",
            "cannonballrun",
            "duckhunt",
            "illbeback",
            "loyalcustomer",
            "looksthatkill",
            "aintgottimetobleed",
            "thisismyboomstick",
            "tasteofherownmedicine",
            "baseballfury",
            "everlastingpatience",
        };

        public static void Unlock(int achievement, uint percentage)
        {
            if (percentage < 100u) return;
            int index = achievement - 1;
            if (index < 0 || index >= Keys.Length)
            {
                Trophies.Unlock("achievement#" + achievement);
                return;
            }
            Trophies.Unlock(Keys[index]);
        }
    }
}
