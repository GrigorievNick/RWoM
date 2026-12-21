using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace TorannMagic.Brands
{
    // Brand manager: every brand link of one brander, with dispel per brand, per pawn and all.
    // Opened from the Brands button in the Grimoire header.
    public class BrandsWindow : Window
    {
        // Extra section drawn under the header (e.g. battle branding); returns the height it used
        public static Func<Rect, Pawn, float> DrawExtraSection;

        private static readonly Color DormantColor = new Color(1f, 0.8f, 0.3f);
        private static readonly Color ActiveColor = new Color(0.6f, 1f, 0.6f);

        private readonly Pawn brander;
        private Vector2 scroll;

        public BrandsWindow(Pawn brander)
        {
            this.brander = brander;
            doCloseX = true;
            closeOnClickedOutside = true;
            draggable = true;
            preventCameraMotion = false;
        }

        public override Vector2 InitialSize => new Vector2(560f, 520f);

        // Grimoire header button, left of the pawn switcher; returns the width it used
        public static float HeaderButton(Rect row, float rightWidth, Pawn pawn)
        {
            try
            {
                if (!BrandOps.HasBrands(pawn) && !BrandOps.KnowsBrands(pawn))
                {
                    return 0f;
                }
                int links = BrandOps.Rows(pawn.GetCompAbilityUserMagic()).Count;
                string label = links > 0 ? "TM_BrandsButton".Translate() + " [" + links + "]" : "TM_BrandsButton".Translate().ToString();
                float w = Mathf.Max(80f, Text.CalcSize(label).x + 16f);
                Rect btn = new Rect(row.xMax - rightWidth - w - 4f, row.y + 3f, w, 24f);
                TooltipHandler.TipRegion(btn, "TM_BrandsButtonTip".Translate());
                if (Widgets.ButtonText(btn, label))
                {
                    Find.WindowStack.TryRemove(typeof(BrandsWindow));
                    Find.WindowStack.Add(new BrandsWindow(pawn));
                }
                return w + 4f;
            }
            catch (Exception e)
            {
                BrandOps.ErrorOnce("brands-button", "Brands button failed; hidden.", e);
                return 0f;
            }
        }

        private static int Pct(float f) => Mathf.RoundToInt(f * 100f);

        public override void DoWindowContents(Rect inRect)
        {
            var actions = new List<Action>();
            try
            {
                Draw(inRect, actions);
            }
            catch (Exception e)
            {
                BrandOps.ErrorOnce("brands-window", "Brands window failed to draw.", e);
            }
            finally
            {
                Text.Anchor = TextAnchor.UpperLeft;
                GUI.color = Color.white;
            }
            foreach (Action a in actions)
            {
                try
                {
                    a();
                }
                catch (Exception e)
                {
                    BrandOps.ErrorOnce("brands-window-action", "Brands window action failed; skipped.", e);
                }
            }
        }

        private void Draw(Rect r, List<Action> actions)
        {
            if (brander == null || brander.Destroyed)
            {
                Close();
                return;
            }
            var comp = brander.GetCompAbilityUserMagic();
            var rows = BrandOps.Rows(comp);
            float y = r.y;

            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(r.x, y, r.width - 30f, 34f), "TM_BrandsTitle".Translate(brander.LabelShortCap));
            Text.Font = GameFont.Small;
            y += 38f;

            // mana regen and Dispel all
            float regen = comp?.mpRegenRate ?? 1f;
            GUI.color = regen < 0f ? ColorLibrary.RedReadable : Color.white;
            string regenText = "TM_BrandsRegenLine".Translate(Pct(regen), rows.Count);
            if (regen < 0f)
            {
                regenText += "  " + "TM_BrandsSicknessWarn".Translate();
            }
            Widgets.Label(new Rect(r.x, y, r.width - 120f, 26f), regenText);
            GUI.color = Color.white;
            if (rows.Count > 0 && Widgets.ButtonText(new Rect(r.xMax - 110f, y, 110f, 26f), "TM_BrandsDispelAll".Translate()))
            {
                actions.Add(() => BrandOps.DispelAll(brander));
            }
            y += 30f;

            if (DrawExtraSection != null)
            {
                y += DrawExtraSection(new Rect(r.x, y, r.width, r.yMax - y), brander);
            }

            Widgets.DrawLineHorizontal(r.x, y, r.width);
            y += 6f;

            // links grouped by pawn, nearest first
            var groups = rows.GroupBy(x => x.target)
                .OrderBy(g => SameMap(g.Key) ? 0 : 1)
                .ThenBy(g => SameMap(g.Key) ? g.Key.Position.DistanceToSquared(brander.Position) : 0)
                .ThenBy(g => g.Key.LabelShort)
                .ToList();

            Rect outRect = new Rect(r.x, y, r.width, r.yMax - y);
            if (groups.Count == 0)
            {
                GUI.color = Color.gray;
                Widgets.Label(outRect, "TM_BrandsNone".Translate());
                GUI.color = Color.white;
                return;
            }
            float viewH = groups.Sum(g => 28f + g.Select(x => x.def).Distinct().Count() * 24f + 4f);
            Rect view = new Rect(0f, 0f, outRect.width - 16f, viewH);
            Widgets.BeginScrollView(outRect, ref scroll, view);
            try
            {
                float vy = 0f;
                foreach (var g in groups)
                {
                    vy = DrawGroup(view.width, vy, g.Key, g.Select(x => x.def).Distinct().ToList(), actions);
                }
            }
            finally
            {
                Widgets.EndScrollView();
            }
        }

        private bool SameMap(Pawn p) => p.Spawned && brander.Spawned && p.Map == brander.Map;

        private float DrawGroup(float width, float vy, Pawn t, List<HediffDef> defs, List<Action> actions)
        {
            Rect head = new Rect(0f, vy, width, 26f);
            Widgets.DrawHighlightIfMouseover(head);
            Rect nameR = new Rect(4f, vy, width * 0.4f, 26f);
            Text.Anchor = TextAnchor.MiddleLeft;
            Widgets.Label(nameR, t.LabelShortCap);
            if (Widgets.ButtonInvisible(nameR))
            {
                actions.Add(() => BrandOps.JumpTo(t));
            }
            TooltipHandler.TipRegion(nameR, "TM_BrandsJumpTip".Translate());
            GUI.color = Color.gray;
            Widgets.Label(new Rect(width * 0.4f + 8f, vy, width * 0.6f - 112f, 26f), BrandOps.WhereText(brander, t));
            GUI.color = Color.white;
            Text.Anchor = TextAnchor.UpperLeft;
            string btn = defs.Count > 1 ? "TM_BrandsDispelPawnAll".Translate() : "TM_BrandsDispel".Translate();
            if (Widgets.ButtonText(new Rect(width - 96f, vy + 1f, 96f, 24f), btn))
            {
                actions.Add(() =>
                {
                    foreach (HediffDef d in defs)
                    {
                        BrandOps.Dispel(brander, t, d);
                    }
                });
            }
            vy += 28f;

            foreach (HediffDef d in defs)
            {
                Rect row = new Rect(20f, vy, width - 20f, 22f);
                Widgets.DrawHighlightIfMouseover(row);
                Texture2D icon = BrandOps.BrandIcon(d);
                if (icon != null)
                {
                    GUI.DrawTexture(new Rect(row.x, vy + 1f, 20f, 20f), icon);
                }
                Text.Anchor = TextAnchor.MiddleLeft;
                Widgets.Label(new Rect(row.x + 26f, vy, row.width * 0.45f, 22f), BrandOps.BrandLabel(d));
                Hediff h = BrandOps.BrandHediff(t, d);
                string status = h == null ? "TM_BrandsStatusMissing".Translate().ToString()
                    : BrandOps.IsDormant(h) ? "TM_BrandsStatusDormant".Translate().ToString()
                    : "TM_BrandsStatusActive".Translate().ToString();
                GUI.color = h == null ? ColorLibrary.RedReadable : BrandOps.IsDormant(h) ? DormantColor : ActiveColor;
                Widgets.Label(new Rect(row.x + 26f + row.width * 0.45f, vy, row.width * 0.3f, 22f), status);
                GUI.color = Color.white;
                Text.Anchor = TextAnchor.UpperLeft;
                Rect x = new Rect(row.xMax - 22f, vy + 1f, 20f, 20f);
                TooltipHandler.TipRegion(x, "TM_BrandsDispelOneTip".Translate(BrandOps.BrandLabel(d), t.LabelShort));
                if (Widgets.ButtonImage(x, Verse.TexButton.Delete))
                {
                    actions.Add(() => BrandOps.Dispel(brander, t, d));
                }
                vy += 24f;
            }
            return vy + 4f;
        }
    }
}
