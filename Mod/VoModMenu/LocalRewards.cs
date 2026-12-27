using System.Linq;
using UnityEngine;
using Object = UnityEngine.Object;

namespace VoLegacy.Mods.VoModMenu
{
    internal static class LocalRewards
    {
        private const string Prefix = "VoModMenu.";
        private const int CoinFloor = 999999;
        private static readonly string[] ShopKeys =
        {
            "CC_BOUGHT", "CH_BOUGHT", "EXTRAPS_BOUGHT", "EXTRAS_BOUGHT", "FLASH_BOUGHT",
            "GRANDPA_BOUGHT", "HO_BOUGHT", "IM_BOUGHT", "NM_BOUGHT", "ROBO_BOUGHT",
            "SH_BOUGHT", "TRAP_BOUGHT", "VERC_BOUGHT"
        };
        private static readonly string[] AchievementKeys =
        {
            "EASY_Car", "EASY_Escape", "EX_AllRouteNo", "EX_AllRouteYes", "EX_Both",
            "EX_BothRobo", "EX_Car", "EX_Door", "EX_Pipe", "EX_Robo",
            "HARD_Both", "HARD_BothRobo", "HARD_Car", "HARD_NoDyingBoth", "HARD_Pipe",
            "HOL_AllRoutesExtrasBoth", "HOL_Both", "HOL_Esc", "HOL_Robo",
            "IM_Both", "IM_Car", "IM_Door", "IM_NoSee", "IM_NoWP", "IM_Pipe", "IM_Robo",
            "NOR_Both", "NOR_Escape", "NOR_Grandpa", "NOR_Robo", "NoDie", "NoWP", "Unseen", "Teddied"
        };
        private static readonly string[] RainbowKeys =
        {
            "Rainbow_CarKey", "Rainbow_WPKey", "Rainbow_Pliers", "Rainbow_ChainCutter", "Rainbow_Screwdriver"
        };

        internal static bool CoinsEnabled => IsEnabled("Coins");

        internal static string ToggleCoins()
        {
            var enabled = !CoinsEnabled;
            PlayerPrefs.SetInt(Prefix + "Coins", enabled ? 1 : 0);
            if (enabled) RefillCoins();
            PlayerPrefs.Save();
            return enabled ? "Unlimited local coins are on." : "Coin refills are off. Your current balance is unchanged.";
        }

        internal static string UnlockShop()
        {
            SetUnlocked(ShopKeys);
            PlayerPrefs.Save();
            return "Local shop unlocks granted. Reopen the shop or reload the main menu.";
        }

        internal static string UnlockRainbow()
        {
            SetUnlocked(RainbowKeys);
            PlayerPrefs.SetInt(Prefix + "Rainbow", 1);
            PlayerPrefs.Save();
            return "Rainbow skins granted and applied to matching items in-game.";
        }

        internal static string UnlockAchievements()
        {
            SetUnlocked(AchievementKeys);
            PlayerPrefs.SetInt(Prefix + "Trophy", 1);
            PlayerPrefs.Save();
            return "Local achievements and trophy granted. Reload the main menu if needed.";
        }

        internal static void Refresh()
        {
            if (CoinsEnabled) RefillCoins();
            if (IsEnabled("Rainbow"))
            {
                foreach (var skin in Object.FindObjectsOfType<ColorVarietyItems>())
                {
                    if (skin.Material != null && skin.Rainbow != null && skin.Material.mainTexture != skin.Rainbow)
                        skin.Material.mainTexture = skin.Rainbow;
                }
            }
            if (!IsEnabled("Trophy")) return;
            var menu = Object.FindObjectOfType<MainMenu>();
            if (menu != null && menu.Trophy != null && !menu.Trophy.activeSelf) menu.Trophy.SetActive(true);
        }

        private static bool IsEnabled(string suffix) => PlayerPrefs.GetInt(Prefix + suffix) != 0;

        private static void RefillCoins()
        {
            if (PlayerPrefs.GetInt("Coins") < CoinFloor) PlayerPrefs.SetInt("Coins", CoinFloor);
        }

        private static void SetUnlocked(string[] keys)
        {
            foreach (var key in keys) PlayerPrefs.SetInt(key, 1);
        }
    }
}
