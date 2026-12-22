using System.Collections.Generic;
using IdleGame.Core;
using IdleGame.Domain;
using UnityEngine;
using UnityEngine.UI;

namespace IdleGame.Presentation
{
    /// <summary>
    /// "장비" 탭 (2단계, 01 §6, D77): 위 줄 [무기]·[방어구] 칩과 강화 횟수(×1·×10·최대, 성장 탭과 같은 모양),
    /// 둘째 줄 장착 요약과 [일괄 합성], 아래 장비 목록.
    /// 목록은 가진 적 있는 장비를 높은 순위부터, 그 아래에 아직 얻지 못한 장비("?")를 둔다.
    /// 줄마다 장비 칸·이름·수량·레벨·장착/보유 효과, [장착] 버튼과 [강화] 버튼 (원). 강화 버튼은 성장 탭과 같은 규칙과 연출:
    /// 꾹 누르면 연속 강화, 강화한 순간 줄 금테·아이콘 튀기·"+n"·레벨 금색, 회색에서 초록으로 바뀌는 순간 금테 (05 §3).
    /// 슬롯·강화 횟수는 화면을 다시 만들어도 남는다 (PanelUiState).
    /// </summary>
    public sealed class EquipmentPanel
    {
        const float RowHeight = 46;
        const float RowGap = 3;
        const float HeaderHeight = 32;
        const float SummaryHeight = 30;
        const float CellSize = 40;
        const float AmountWidth = 122;
        const float EquipButtonWidth = 58;
        const float EnhanceButtonWidth = 96;

        const float FlashTime = 0.15f;
        const float RowFlashTime = 0.15f;
        const float IconBounceTime = 0.1f;
        const float PlusLife = 0.6f;
        const float PlusRise = 12f;
        const float LvGoldTime = 0.3f;

        static readonly Color ChipOnText = new Color32(58, 32, 14, 255);
        static readonly Color CantAfford = new Color32(255, 128, 120, 255);
        static readonly Color PlusColor = new Color32(140, 240, 140, 255);

        sealed class Row
        {
            public RectTransform Root;
            public ItemCell Cell;
            public Text Name;
            public Text Value;
            public Ui.ButtonParts Equip;
            public Ui.ButtonParts Enhance;
            public Image CostIcon;
            public HoldRepeat Hold;
            public int Index = -1;
            /// <summary>[강화]·[장착]을 누른 순간 이 줄이 가리키던 장비 (손을 뗄 때 다르면 클릭을 버린다). 버튼마다 따로 둔다.</summary>
            public int PressedEnhance = -1;
            public int PressedEquip = -1;
            public float CostLayoutScale;
            public string NameFitted;
            public string ValueFitted;
            public float NameScale;
            public float ValueScale;
            public float NameWidth;
            public float ValueWidth;

            // 강화 연출 (05 §3, 성장 탭과 같은 규칙)
            public Image Flash;
            public float FlashLeft;
            public bool Known;
            public bool WasActive;
            public Image RowFlash;
            public float RowFlashLeft;
            public float IconBounceLeft;
            public Text Plus;
            public Outline PlusOutline;
            public Vector2 PlusPos;
            public float PlusAge = -1f;
            public float LvGoldLeft;
            public int RepeatFx;
            public int PendingCount;
        }

        readonly GameSession session;
        readonly PanelUiState state;
        readonly float width;
        readonly Row[] rows = new Row[EquipmentCatalog.PerSlot];
        readonly Ui.ButtonParts weaponTab;
        readonly Ui.ButtonParts armorTab;
        readonly Ui.ButtonParts synthAll;
        readonly Image[] amountOn = new Image[3];
        readonly Text[] amountLabels = new Text[3];
        readonly Text summary;
        readonly ScrollRect scroll;
        readonly List<int> order = new List<int>();

        public EquipmentPanel(GameSession session, RectTransform parent, float width, float height, PanelUiState state)
        {
            this.session = session;
            this.state = state;
            this.width = width;
            var panel = Ui.TopLeft(Ui.Rect(parent, "EquipmentPanel"), 0, 0, width, height);

            weaponTab = Chip(panel, "Weapon", "무기", () => SetSlot(EquipSlot.Weapon));
            Ui.TopLeft(weaponTab.Image.rectTransform, 6, 4, 64, 24);
            armorTab = Chip(panel, "Armor", "방어구", () => SetSlot(EquipSlot.Armor));
            Ui.TopLeft(armorTab.Image.rectTransform, 74, 4, 64, 24);

            // 강화 횟수 (성장 탭 UpgradePanel과 같은 분절 버튼, 누르는 범위는 칸마다 40×32)
            var seg = UiSkin.Frame(panel, "Amount", "pill");
            Ui.TopRight(seg.rectTransform, 6, 6, AmountWidth, 20);
            float segLeft = width - 6 - AmountWidth;
            string[] labels = { "×1", "×10", "최대" };
            for (int i = 0; i < 3; i++)
            {
                var a = (BuyAmount)i;
                amountOn[i] = UiSkin.Frame(seg.rectTransform, "On" + i, "chip_on");
                Ui.TopLeft(amountOn[i].rectTransform, 2 + 40 * i, 2, 38, 16);
                amountLabels[i] = Ui.Label(seg.rectTransform, "Label" + i, 10, Ui.SubText, TextAnchor.MiddleCenter, bold: true, shadow: false);
                Ui.TopLeft(amountLabels[i].rectTransform, 2 + 40 * i, 2, 38, 16);
                amountLabels[i].text = labels[i];
                var hit = Ui.Box(panel, "AmountHit" + i, new Color(0, 0, 0, 0), raycast: true);
                Ui.TopLeft(hit.rectTransform, segLeft + 1 + 40 * i, 0, 40, HeaderHeight);
                var button = hit.gameObject.AddComponent<Button>();
                button.transition = Selectable.Transition.None;
                button.onClick.AddListener(() =>
                {
                    state.EquipAmount = a;
                    Refresh();
                });
            }

            summary = Ui.Label(panel, "Summary", 12, Ui.SubText, TextAnchor.MiddleLeft);
            Ui.TopLeft(summary.rectTransform, 12, HeaderHeight, width - 24 - 92, SummaryHeight);
            synthAll = UiSkin.Button(panel, "SynthAll", "btn_blue", "일괄 합성", () => session.SynthesizeAll(), 12);
            Ui.TopRight(synthAll.Image.rectTransform, 6, HeaderHeight + 2, 86, 26);

            var viewport = Ui.Box(panel, "Viewport", new Color(0, 0, 0, 0), raycast: true).rectTransform;
            float top = HeaderHeight + SummaryHeight + 2;
            Ui.TopLeft(viewport, 0, top, width, height - top);
            viewport.gameObject.AddComponent<RectMask2D>();
            var content = Ui.TopLeft(Ui.Rect(viewport, "Content"), 0, 0, width, rows.Length * (RowHeight + RowGap) + 6);
            scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 20;
            scroll.onValueChanged.AddListener(_ => StopHolds());   // 목록이 움직이면 꾹 누르기 반복을 멈춘다

            for (int i = 0; i < rows.Length; i++) rows[i] = MakeRow(content, i);
        }

        static Ui.ButtonParts Chip(RectTransform parent, string name, string label, UnityEngine.Events.UnityAction onClick)
        {
            var chip = UiSkin.Button(parent, name, "chip_off", label, onClick, 12);
            Ui.NoShadow(chip.Label);
            var hit = Ui.Box(chip.Image.transform, "Hit", new Color(0, 0, 0, 0), raycast: true);
            Ui.Stretch(hit.rectTransform, 0, -4, 0, -4);
            return chip;
        }

        Row MakeRow(RectTransform list, int i)
        {
            var bg = UiSkin.Frame(list, "Row" + i, "row");
            var row = new Row { Root = bg.rectTransform };
            Ui.TopLeft(row.Root, 6, i * (RowHeight + RowGap), width - 12, RowHeight);

            row.Cell = new ItemCell(row.Root, "Cell", CellSize, withLabel: false);
            Ui.TopLeft(row.Cell.Root, 3, 3, CellSize, CellSize);

            row.Name = Ui.Label(row.Root, "Name", 12, Ui.Text, bold: true);
            Ui.TopLeft(row.Name.rectTransform, 50, 6, width - 228, 16);
            row.Value = Ui.Label(row.Root, "Value", 12, Ui.SubText);
            Ui.TopLeft(row.Value.rectTransform, 50, 24, width - 228, 16);

            // 강화 버튼: 윗줄 "강화"(×10이면 "강화 ×10"), 아랫줄 [원 아이콘][비용]. 꾹 누르면 연속 강화, 반복한 뒤 손을 뗄 때의 클릭은 버린다.
            // 누른 순간의 장비를 기억해 두고, 손을 뗄 때 줄이 다른 장비로 바뀌었으면(새 장비 등록으로 순서가 바뀜) 클릭을 버린다
            row.Enhance = UiSkin.Button(row.Root, "Enhance", "btn_green", "강화", null, 12, twoLines: true);
            var hold = row.Enhance.Image.gameObject.AddComponent<HoldRepeat>();
            hold.Init(row.Enhance.Button, () => OnEnhance(row));
            hold.Pressed += () =>
            {
                row.PressedEnhance = row.Index;
                row.RepeatFx = 0;
                row.PendingCount = 0;
            };
            row.Hold = hold;
            row.Enhance.Button.onClick.AddListener(() =>
            {
                if (!hold.ConsumeClick() && row.Index == row.PressedEnhance) OnEnhance(row);
            });
            Ui.TopRight(row.Enhance.Image.rectTransform, 4, 4, EnhanceButtonWidth, RowHeight - 8);
            row.Enhance.Label.fontSize = 10;
            row.Enhance.Label.fontStyle = FontStyle.Bold;
            row.Enhance.Sub.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.6f);
            var srt = row.Enhance.Sub.rectTransform;
            srt.offsetMin = new Vector2(srt.offsetMin.x, 3);
            srt.offsetMax = new Vector2(srt.offsetMax.x, 1);
            row.CostIcon = UiSkin.Icon(row.Enhance.Content, "CostIcon", "ico_coin");
            var crt = row.CostIcon.rectTransform;
            crt.anchorMin = crt.anchorMax = Vector2.zero;
            crt.pivot = Vector2.zero;
            // 회색이던 강화 버튼이 누를 수 있게 바뀌는 순간 0.15초 금테 (05 §3)
            row.Flash = UiSkin.Frame(row.Enhance.Image.rectTransform, "Flash", "tab_on");
            Ui.Stretch(row.Flash.rectTransform);
            row.Flash.enabled = false;

            row.Equip = UiSkin.Button(row.Root, "Equip", "btn_blue", "장착", null, 12);
            row.Equip.Image.gameObject.AddComponent<PointerDownRelay>().Down += () => row.PressedEquip = row.Index;
            row.Equip.Button.onClick.AddListener(() =>
            {
                if (row.Index >= 0 && row.Index == row.PressedEquip) session.Equip(row.Index);
            });
            Ui.TopRight(row.Equip.Image.rectTransform, 4 + EnhanceButtonWidth + 4, 9, EquipButtonWidth, 28);

            // 강화한 순간: 줄 크기 금테 0.15초 + 장비 칸 위에서 "+n"이 12px 떠오름 (줄 안이라 목록 가장자리에 잘리지 않음)
            row.RowFlash = UiSkin.Frame(row.Root, "RowFlash", "tab_on");
            Ui.Stretch(row.RowFlash.rectTransform);
            row.RowFlash.enabled = false;
            row.Plus = Ui.Label(row.Root, "Plus", 12, PlusColor, TextAnchor.LowerCenter, bold: true, shadow: false);
            Ui.TopLeft(row.Plus.rectTransform, 3 + CellSize / 2 - 30, 22, 60, 16);
            row.PlusPos = row.Plus.rectTransform.anchoredPosition;
            row.PlusOutline = Ui.AddOutline(row.Plus);
            row.Plus.gameObject.SetActive(false);
            return row;
        }

        void OnEnhance(Row row)
        {
            if (row.Index >= 0) session.Enhance(row.Index, state.EquipAmount);
        }

        void StopHolds()
        {
            foreach (var r in rows) r?.Hold?.Stop();
        }

        void SetSlot(EquipSlot s)
        {
            if (state.EquipSlot == s) return;
            state.EquipSlot = s;
            StopHolds();
            scroll.content.anchoredPosition = Vector2.zero;
            Refresh();
        }

        // ------------------------------------------------------------ 강화 연출

        /// <summary>장비 강화 이벤트: 그 장비 줄이 보이면 금테·아이콘 튀기·"+n"·레벨 금색. 꾹 눌러 반복하는 중에는 3번에 1번만.</summary>
        public void Handle(GameEvent e)
        {
            if (e.Type != GameEventType.EquipmentEnhanced) return;
            foreach (var row in rows)
            {
                if (row.Index != e.Int) continue;
                Feedback(row, (int)e.Amount);
                return;
            }
        }

        static void Feedback(Row row, int count)
        {
            if (row.Hold.Repeating)
            {
                // 꾹 눌러 반복하는 중: 금테는 계속 켜 두고, 나머지 연출은 3번에 1번만 — 건너뛴 횟수는 모아 "+3"처럼 보여 준다
                row.RowFlashLeft = RowFlashTime;
                row.PendingCount += count;
                if (row.RepeatFx++ % 3 != 0) return;
                count = row.PendingCount;
                row.PendingCount = 0;
            }
            else
            {
                row.RepeatFx = 0;
                row.PendingCount = 0;
            }
            row.RowFlashLeft = RowFlashTime;
            row.IconBounceLeft = IconBounceTime;
            row.LvGoldLeft = LvGoldTime;
            row.PlusAge = 0f;
            Ui.SetText(row.Plus, "+" + count);
            row.Plus.gameObject.SetActive(true);
            PlacePlus(row, 0f);
        }

        /// <summary>"+n": 12px 떠오르며 0.6초 (뒤 40%에서 흐려짐) — 성장 탭과 같음.</summary>
        static void PlacePlus(Row row, float t)
        {
            float ease = 1f - (1f - t) * (1f - t);
            row.Plus.rectTransform.anchoredPosition = row.PlusPos + new Vector2(0, Mathf.Round(PlusRise * ease));
            float a = t < 0.6f ? 1f : 1f - (t - 0.6f) / 0.4f;
            var c = PlusColor;
            c.a = a;
            row.Plus.color = c;
            row.PlusOutline.effectColor = new Color(0.07f, 0.04f, 0.1f, 0.85f * a);
        }

        /// <summary>매 프레임: 금테·아이콘 튀기·"+n"의 남은 시간.</summary>
        public void Tick(float dt)
        {
            foreach (var row in rows)
            {
                if (row.FlashLeft > 0) row.FlashLeft -= dt;
                bool on = row.FlashLeft > 0;
                if (row.Flash.enabled != on) row.Flash.enabled = on;

                if (row.RowFlashLeft > 0) row.RowFlashLeft -= dt;
                bool rowOn = row.RowFlashLeft > 0;
                if (row.RowFlash.enabled != rowOn) row.RowFlash.enabled = rowOn;

                if (row.IconBounceLeft > 0) row.IconBounceLeft -= dt;
                row.Cell.SetBounce(row.IconBounceLeft > 0);

                if (row.LvGoldLeft > 0) row.LvGoldLeft -= dt;

                if (row.PlusAge >= 0f)
                {
                    row.PlusAge += dt;
                    float t = row.PlusAge / PlusLife;
                    if (t >= 1f)
                    {
                        row.PlusAge = -1f;
                        row.Plus.gameObject.SetActive(false);
                    }
                    else
                    {
                        PlacePlus(row, t);
                    }
                }
            }
        }

        // ------------------------------------------------------------ 그리기

        public void Refresh()
        {
            var inv = session.Equipment;
            var d = session.Config.Equipment;
            var slot = state.EquipSlot;
            SetChip(weaponTab, slot == EquipSlot.Weapon);
            SetChip(armorTab, slot == EquipSlot.Armor);
            for (int i = 0; i < 3; i++)
            {
                bool on = (int)state.EquipAmount == i;
                if (amountOn[i].enabled != on) amountOn[i].enabled = on;
                amountLabels[i].color = on ? ChipOnText : Ui.SubText;
            }

            int equipped = inv.Equipped(slot);
            double own = StatCalculator.OwnPercent(session.Config, inv, slot);
            string stat = slot == EquipSlot.Weapon ? "공격력" : "체력";
            string eq = equipped < 0
                ? "장착한 장비 없음"
                : $"장착 <color={EquipView.GradeHex(EquipmentCatalog.GradeOf(equipped))}>{EquipView.ShortName(equipped)}</color> Lv.{inv.Level[equipped]} · {stat} +{EquipView.Percent(EquipmentMath.EquipEffect(d, equipped, inv.Level[equipped]))}";
            Ui.SetText(summary, $"{eq}\n<size=10>보유 효과 합 {stat} +{EquipView.Percent(own)}</size>");

            // 가진 적 있는 장비(높은 순위부터) → 아직 얻지 못한 장비(높은 순위부터)
            order.Clear();
            int start = (int)slot * EquipmentCatalog.PerSlot;
            for (int r = EquipmentCatalog.MaxRank; r >= 0; r--)
            {
                if (inv.Registered[start + r]) order.Add(start + r);
            }
            for (int r = EquipmentCatalog.MaxRank; r >= 0; r--)
            {
                if (!inv.Registered[start + r]) order.Add(start + r);
            }
            for (int i = 0; i < rows.Length; i++) Bind(rows[i], order[i]);

            // 일괄 합성은 두 슬롯을 다 합성하므로(01 §6.5) 켜는 기준도 두 슬롯 전부
            bool canSynth = false;
            for (int i = 0; i < EquipmentCatalog.Count && !canSynth; i++)
            {
                canSynth = !EquipmentCatalog.IsTop(i) && inv.Spare(i) >= d.SynthesizeCount;
            }
            synthAll.Button.interactable = canSynth;
            UiSkin.SetStyle(synthAll, canSynth ? "btn_blue" : "btn_gray");
        }

        void Bind(Row row, int index)
        {
            var inv = session.Equipment;
            var d = session.Config.Equipment;
            bool known = inv.Registered[index];
            bool changed = row.Index != index;
            if (changed)
            {
                // 줄이 다른 장비로 바뀌었다 (새 장비 등록으로 순서가 바뀜): 연속 강화를 멈추고 연출·금테 기억을 지운다
                row.Hold.Stop();
                row.Known = false;
                row.FlashLeft = row.RowFlashLeft = row.IconBounceLeft = row.LvGoldLeft = 0;
                row.PlusAge = -1f;   // 앞 장비의 "+n"이 새 장비 위로 떠오르지 않게
                row.Plus.gameObject.SetActive(false);
            }
            row.Index = index;
            row.Cell.Set(index, known, false);
            int grade = EquipmentCatalog.GradeOf(index);
            string name = $"<color={EquipView.GradeHex(grade)}>{EquipView.ShortName(index)}</color>";
            if (!known)
            {
                Fit(row.Name, name, null, ref row.NameFitted, ref row.NameScale, ref row.NameWidth, width - 166);
                Fit(row.Value, "아직 얻지 못함", null, ref row.ValueFitted, ref row.ValueScale, ref row.ValueWidth, width - 166);
                SetVisible(row.Equip, false);
                SetVisible(row.Enhance, false);
                return;
            }

            // 장착: 가진 장비만. 장착 중이면 "장착 중"
            bool isEquipped = inv.Equipped(EquipmentCatalog.SlotOf(index)) == index;
            bool owned = inv.Count[index] > 0;
            SetVisible(row.Equip, owned);
            if (owned)
            {
                Ui.SetText(row.Equip.Label, isEquipped ? "장착 중" : "장착");
                row.Equip.Button.interactable = !isEquipped;
                UiSkin.SetStyle(row.Equip, isEquipped ? "btn_gold" : "btn_blue");
            }

            // 이름·효과 글씨는 버튼 앞까지만: 넘치면 10으로 줄이고(05 §2.1 크기), 그래도 넘치면 짧게 (가로 360에서 [장착] 밑에 가려지지 않게)
            float free = owned ? width - 228 : width - 166;
            int level = inv.Level[index];
            string lv = row.LvGoldLeft > 0 ? "#FFD148" : "#A0A8BA";   // 강화한 순간 0.3초 금색
            Fit(row.Name, $"{name}  ×{inv.Count[index]}  <size=10><color={lv}>Lv.{level}</color></size>",
                $"{name} ×{inv.Count[index]} <size=10><color={lv}>Lv.{level}</color></size>", ref row.NameFitted, ref row.NameScale,
                ref row.NameWidth, free);
            string eqPct = EquipView.Percent(EquipmentMath.EquipEffect(d, index, level));
            string ownPct = EquipView.Percent(EquipmentMath.OwnEffect(d, index, level));
            Fit(row.Value, $"장착 +{eqPct} · 보유 +{ownPct}", $"+{eqPct} · +{ownPct}", ref row.ValueFitted, ref row.ValueScale,
                ref row.ValueWidth, free);

            // 강화 (원). ×10·최대는 실제로 올릴 횟수를 보여 준다
            SetVisible(row.Enhance, true);
            var q = session.EnhanceQuote(index, state.EquipAmount);
            if (q.MaxedOut)
            {
                Ui.SetText(row.Enhance.Label, "최대 레벨");
                Ui.SetText(row.Enhance.Sub, "MAX");
                row.CostIcon.enabled = false;
                row.Enhance.Sub.alignment = TextAnchor.MiddleCenter;
                Ui.SetLeft(row.Enhance.Sub.rectTransform, 2);
                row.Enhance.Sub.color = Color.white;
                row.Enhance.Button.interactable = false;
                UiSkin.SetStyle(row.Enhance, "btn_gold");
                Track(row, false);
                return;
            }
            Ui.SetText(row.Enhance.Label, state.EquipAmount == BuyAmount.One ? "강화" : $"강화 ×{q.Count}");
            bool textChanged = Ui.SetText(row.Enhance.Sub, KoreanNumberFormatter.Format(q.Cost));
            if (textChanged || changed || !row.CostIcon.enabled || row.CostLayoutScale != Ui.CanvasScale(row.Enhance.Sub))
            {
                // [원 아이콘][비용]을 한 덩어리로 가운데에. 잰 뒤 캔버스 배율이 바뀌면 다시 잰다 (화면을 다시 만든 직후에는 배율 1로 잼)
                row.CostIcon.enabled = true;
                int tw = Mathf.CeilToInt(row.Enhance.Sub.preferredWidth);
                float bw = row.Enhance.Image.rectTransform.sizeDelta.x;
                float gx = Mathf.Floor((bw - (18 + tw)) / 2);
                row.CostIcon.rectTransform.anchoredPosition = new Vector2(gx, 3);
                row.Enhance.Sub.alignment = TextAnchor.MiddleLeft;
                Ui.SetLeft(row.Enhance.Sub.rectTransform, gx + 18);
                row.CostLayoutScale = Ui.CanvasScale(row.Enhance.Sub);
            }
            row.Enhance.Sub.color = q.Affordable ? Color.white : CantAfford;
            row.Enhance.Button.interactable = q.Affordable;
            UiSkin.SetStyle(row.Enhance, q.Affordable ? "btn_green" : "btn_gray");
            Track(row, q.Affordable);
        }

        /// <summary>
        /// 글씨를 maxWidth 안에 맞춘다: 12로 넘치면 10으로(05 §2.1의 크기만), 그래도 넘치면 짧은 글(brief)로.
        /// 같은 글·같은 캔버스 배율이면 다시 재지 않는다 (0.1초마다 그리므로).
        /// </summary>
        static void Fit(Text t, string full, string brief, ref string fitted, ref float fittedScale, ref float fittedWidth, float maxWidth)
        {
            float scale = Ui.CanvasScale(t);
            if (fitted == full && fittedScale == scale && fittedWidth == maxWidth) return;
            fitted = full;
            fittedScale = scale;
            fittedWidth = maxWidth;
            t.fontSize = 12;
            t.text = full;
            if (t.preferredWidth <= maxWidth) return;
            t.fontSize = 10;
            if (brief == null || t.preferredWidth <= maxWidth) return;
            t.text = brief;
        }

        /// <summary>회색이던 강화 버튼이 누를 수 있게 바뀐 순간을 잡아 금테를 잠깐 켠다 (처음 그릴 때는 빼고).</summary>
        static void Track(Row row, bool active)
        {
            if (active && row.Known && !row.WasActive) row.FlashLeft = FlashTime;
            row.WasActive = active;
            row.Known = true;
        }

        static void SetVisible(Ui.ButtonParts b, bool on)
        {
            if (b.Image.gameObject.activeSelf != on) b.Image.gameObject.SetActive(on);
        }

        static void SetChip(Ui.ButtonParts chip, bool on)
        {
            UiSkin.SetFrame(chip.Image, on ? "chip_on" : "chip_off");
            chip.Label.color = on ? ChipOnText : Ui.Text;
        }
    }
}
