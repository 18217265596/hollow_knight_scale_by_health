using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Modding;
using Modding.Menu;
using Modding.Menu.Config;
using UnityEngine;
using UnityEngine.UI;

namespace GodhomeMaskScale
{
    public sealed partial class MaskScaleMod : ICustomMenuMod, IGlobalSettings<MultiplierProfile>
    {
        private static readonly string[] CategoryNames = { "Combat & Size", "Movement & Dash", "Jump Height" };
        public bool ToggleButtonInsideMenu { get { return false; } }

        public void OnLoadGlobal(MultiplierProfile settings) { profile = MultiplierProfile.Normalize(settings); }
        public MultiplierProfile OnSaveGlobal() { return profile; }

        public MenuScreen GetMenuScreen(MenuScreen modListMenu, ModToggleDelegates? toggleDelegates)
        {
            MenuButton back;
            var root = MenuUtils.CreateMenuBuilderWithBackButton("Godhome Mask Scale", modListMenu, out back);
            root.AddContent(RegularGridLayout.CreateVerticalLayout(64f, new Vector2(0f, 172f)), panel =>
            {
                for (int category = 0; category < CategoryNames.Length; category++)
                {
                    for (int part = 0; part < 2; part++)
                    {
                        int index = category;
                        int first = part == 0 ? 0 : 5;
                        int last = part == 0 ? 5 : 9;
                        string label = CategoryNames[index] + (part == 0 ? "   1–5" : "   6–9+");
                        var detail = MenuUtils.CreateMenuScreen(label, CreateOptions(index, first, last), root.Screen);
                        panel.AddMenuButton(label, new MenuButtonConfig
                        {
                            Label = label,
                            Proceed = true,
                            SubmitAction = _ => UIManager.instance.UIGoToDynamicMenu(detail),
                            CancelAction = _ => UIManager.instance.UIGoToDynamicMenu(modListMenu)
                        });
                    }
                }
            });
            return root.Build();
        }

        internal static List<IMenuMod.MenuEntry> CreateOptions(int category, int first, int last)
        {
            var result = new List<IMenuMod.MenuEntry>();
            for (int i = first; i < last; i++)
            {
                int tier = i;
                int limit = MultiplierProfile.Maxima[category];
                var values = Enumerable.Range(1, Math.Min(200, limit)).
                    Concat(Enumerable.Range(21, Math.Max(0, (limit - 200) / 10)).Select(n => n * 10)).
                    Concat(new[] { profile.Row(category)[tier] }).Distinct().OrderBy(x => x).ToArray();
                result.Add(new IMenuMod.MenuEntry
                {
                    Name = tier == 8 ? "9+ Masks" : (tier + 1).ToString(CultureInfo.InvariantCulture) + (tier == 0 ? " Mask" : " Masks"),
                    Description = "100% is the original game value",
                    Values = values.Select(n => n.ToString(CultureInfo.InvariantCulture) + "%").ToArray(),
                    Saver = selected => profile.Row(category)[tier] = values[selected],
                    Loader = () => Array.IndexOf(values, profile.Row(category)[tier])
                });
            }
            return result;
        }
    }
}
