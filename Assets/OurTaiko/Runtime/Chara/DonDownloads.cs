using System;

namespace OurTaiko.Chara
{
    // OurTaikoView_Web's stand-in for the game's DonDownloads: the embedded player has no account and
    // downloads nothing, so every seat wears the plain Don the build carries (costume 0, DonLook.Default).
    // DonLooks and DonView use only these two members.
    public static class DonDownloads
    {
        // A seat's look never changes here; DonView still listens as it does in the game.
        public static event Action<int> Changed { add { } remove { } }

        public static DonLook For(int seat) => DonLook.Default(Math.Clamp(seat, 0, 1));
    }
}
