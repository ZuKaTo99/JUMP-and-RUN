using System;
using System.Collections.Generic;
using System.Drawing;

namespace JUMP_and_RUN
{
    internal enum ShopItemType
    {
        Skin,
        Trail,
        Aura
    }

    internal sealed class ShopItem
    {
        public string Id;
        public ShopItemType Type;
        public string Name;
        public int Price;
        public string Description;
        public Color Primary;
        public Color Secondary;

        public ShopItem(string id, ShopItemType type, string name, int price, string description, Color primary, Color secondary)
        {
            Id = id;
            Type = type;
            Name = name;
            Price = price;
            Description = description;
            Primary = primary;
            Secondary = secondary;
        }
    }

    internal static class ShopCatalog
    {
        public static readonly List<ShopItem> Items = new List<ShopItem>();

        static ShopCatalog()
        {
            // Default (immer vorhanden)
            Items.Add(new ShopItem(
                "skin_default", ShopItemType.Skin, "Default Blue", 0,
                "Der Klassiker. Einfach sauber und gut lesbar.", Color.DeepSkyBlue, Color.White));

            Items.Add(new ShopItem(
                "trail_none", ShopItemType.Trail, "Kein Schweif", 0,
                "Ohne Trail. Für pures Gameplay (und bisschen Performance).", Color.Transparent, Color.Transparent));

            Items.Add(new ShopItem(
                "aura_none", ShopItemType.Aura, "Keine Aura", 0,
                "Keine Zusatz-Aura um den Spieler.", Color.Transparent, Color.Transparent));

            // --- Skins (24+) ---
            AddSkin("skin_neon_red", "Neon Red", 120, "Richtig aggressiv – sieht auf dunklem Hintergrund brutal aus.", Color.FromArgb(255, 0, 51));
            AddSkin("skin_neon_green", "Neon Green", 120, "Cyber-Lime Look. Sehr gut sichtbar.", Color.FromArgb(57, 255, 20));
            AddSkin("skin_neon_blue", "Neon Blue", 120, "Klarer Neon-Blue Glow.", Color.FromArgb(0, 170, 255));
            AddSkin("skin_violet_pulse", "Violet Pulse", 150, "Violett mit leichtem Retro-Vibe.", Color.FromArgb(170, 0, 255));
            AddSkin("skin_cyan_glow", "Cyan Glow", 150, "Eisiges Cyan, passt zu Ice-Theme.", Color.FromArgb(0, 255, 255));
            AddSkin("skin_ultra_pink", "Ultra Pink", 150, "Arcade-Pink, fällt sofort auf.", Color.FromArgb(255, 0, 170));
            AddSkin("skin_lava_orange", "Lava Orange", 160, "Warm & gefährlich – passt zu Lava.", Color.FromArgb(255, 110, 0));
            AddSkin("skin_sun_yellow", "Sun Yellow", 160, "Knallgelb – für Speedruns.", Color.FromArgb(255, 230, 0));
            AddSkin("skin_arcade_gold", "Arcade Gold", 220, "Echtes Gold-Gefühl (dezent, nicht zu grell).", Color.FromArgb(212, 175, 55));
            AddSkin("skin_wine_red", "Wine Red", 200, "Dunkelrot, richtig edel.", Color.FromArgb(120, 0, 20));
            AddSkin("skin_matrix_green", "Matrix Green", 200, "Wie ein grüner Code-Regen.", Color.FromArgb(0, 210, 90));
            AddSkin("skin_royal_blue", "Royal Blue", 200, "Satter Blauton, sauberer Kontrast.", Color.FromArgb(30, 80, 255));
            AddSkin("skin_mint", "Mint", 200, "Frisch und leicht, nicht zu grell.", Color.FromArgb(0, 220, 180));
            AddSkin("skin_ice_blue", "Ice Blue", 210, "Sehr helles Blau – crisp.", Color.FromArgb(160, 220, 255));
            AddSkin("skin_space_gray", "Space Gray", 210, "Dunkles Grau mit gutem Rand.", Color.FromArgb(80, 80, 90));
            AddSkin("skin_snow_white", "Snow White", 230, "Weißer Body, mega clean.", Color.FromArgb(245, 245, 245));
            AddSkin("skin_shadow_black", "Shadow Black", 260, "Fast schwarz – mit starkem Rand.", Color.FromArgb(18, 18, 18));
            AddSkin("skin_purple_night", "Purple Night", 230, "Dunkelviolett, kommt gut bei Neon.", Color.FromArgb(70, 0, 110));
            AddSkin("skin_toxic_lime", "Toxic Lime", 240, "Giftgrün, richtig auffällig.", Color.FromArgb(190, 255, 0));
            AddSkin("skin_ocean", "Ocean", 240, "Meerblau, ruhig aber klar.", Color.FromArgb(0, 120, 190));
            AddSkin("skin_copper", "Copper", 240, "Kupfer/Metal vibe.", Color.FromArgb(184, 115, 51));
            AddSkin("skin_lilac", "Lilac", 240, "Pastell-Lila, nice für Abwechslung.", Color.FromArgb(200, 140, 255));
            AddSkin("skin_sunset", "Sunset", 260, "Orange-Pink Verlauf Look (ohne Gradient, aber Farbton passt).", Color.FromArgb(255, 80, 120));
            AddSkin("skin_emerald", "Emerald", 260, "Smaragdgrün, edel.", Color.FromArgb(0, 160, 90));

            // --- Trails ---
            AddTrail("trail_neon_red", "Neon Trail (Red)", 260, "Neon-Schweif in Rot. Sieht schnell aus.", Color.FromArgb(255, 0, 51));
            AddTrail("trail_neon_green", "Neon Trail (Green)", 260, "Neon-Schweif in Grün.", Color.FromArgb(57, 255, 20));
            AddTrail("trail_ice", "Ice Trail", 320, "Eisiger Schweif, eher ruhig.", Color.FromArgb(160, 220, 255));
            AddTrail("trail_fire", "Fire Trail", 360, "Feueriger Schweif (Orange/Rot Feeling).", Color.FromArgb(255, 120, 0));
            AddTrail("trail_shadow", "Shadow Trail", 380, "Dunkler Schweif, eher subtil.", Color.FromArgb(40, 40, 40));
            AddTrail("trail_sparks", "Sparks Trail", 420, "Funken-Schweif, etwas wilder.", Color.FromArgb(255, 230, 0));
            AddTrail("trail_plasma", "Plasma Trail", 480, "Plasma-Look in Lila/Cyan.", Color.FromArgb(170, 0, 255), Color.FromArgb(0, 255, 255));
            AddTrail("trail_rainbow", "Rainbow Trail", 650, "Regenbogen-Schweif. Der Klassiker.", Color.White);

            // --- Auras ---
            AddAura("aura_neon_red", "Aura: Neon Red", 220, "Dezente Aura um den Spieler (Rot).", Color.FromArgb(255, 0, 51));
            AddAura("aura_neon_green", "Aura: Neon Green", 220, "Dezente Aura um den Spieler (Grün).", Color.FromArgb(57, 255, 20));
            AddAura("aura_gold", "Aura: Gold Halo", 350, "Goldener Ring (passt gut zu Score/Jewel Look).", Color.FromArgb(212, 175, 55));
            AddAura("aura_ice", "Aura: Ice Halo", 350, "Heller, frostiger Glow.", Color.FromArgb(160, 220, 255));
            AddAura("aura_inferno", "Aura: Inferno", 420, "Wärmerer Glow, fast wie Hitze.", Color.FromArgb(255, 110, 0));
            AddAura("aura_violet", "Aura: Violet", 420, "Violetter Glow, sehr neonig.", Color.FromArgb(170, 0, 255));
        }

        private static void AddSkin(string id, string name, int price, string desc, Color c)
        {
            Items.Add(new ShopItem(id, ShopItemType.Skin, name, price, desc, c, Color.White));
        }

        private static void AddTrail(string id, string name, int price, string desc, Color c)
        {
            Items.Add(new ShopItem(id, ShopItemType.Trail, name, price, desc, c, Color.Transparent));
        }

        private static void AddTrail(string id, string name, int price, string desc, Color c1, Color c2)
        {
            Items.Add(new ShopItem(id, ShopItemType.Trail, name, price, desc, c1, c2));
        }

        private static void AddAura(string id, string name, int price, string desc, Color c)
        {
            Items.Add(new ShopItem(id, ShopItemType.Aura, name, price, desc, c, Color.Transparent));
        }

        public static ShopItem Get(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return null;

            id = id.Trim();
            for (int i = 0; i < Items.Count; i++)
            {
                if (Items[i].Id.Equals(id, StringComparison.OrdinalIgnoreCase))
                    return Items[i];
            }

            return null;
        }

        public static string TypeLabel(ShopItemType t)
        {
            if (t == ShopItemType.Skin) return "Skin";
            if (t == ShopItemType.Trail) return "Trail";
            return "Aura";
        }
    }
}
