using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TcgBattle.Data;
using TcgBattle.Gameplay;

namespace TcgBattle.UI
{
    public partial class BattleUI
    {
        private const float BoardHeight = 1080f;
        private static readonly Color ZoneLine = new Color32(235, 219, 250, 110);
        private static readonly Color ZoneText = new Color32(242, 236, 250, 220);
        private static readonly Color ControlFill = new Color32(44, 28, 72, 238);
        private RectTransform safeViewport;
        private BattleBoardLayout boardLayout;
        private Image playmat, divider;
        private RectTransform playerDiscardZone, botDiscardZone;
        private Image playerDiscardArt, botDiscardArt;
        private RectTransform playerDeckZone, botDeckZone;
        private Image[] playerEnergyTokens, botEnergyTokens, playerEnergySockets, botEnergySockets;
        private Button settingsButton, pauseButton;
        private TMP_Text endButtonLabel;
        private GameObject attackMenu;
        private Button primaryAttack, alternateAttack;
        private TMP_Text primaryAttackLabel, alternateAttackLabel;
        private Image endTurnFace;
        private GameObject boardMenu;
        private RectTransform overContent;
        private TMP_Text boardMenuTitle, boardMenuRules;
        private CardView boardDragSource;
        private CardInstance boardDragCard, boardDroppedCard;
        private CanvasGroup boardDragSourceGroup;
        private Image boardDragGhost;
        private float boardDragSourceAlpha;
        private int boardDragPointer;
        private Vector2 boardDragOffset;

        private void BindBoardDrag(CardView view)
        {
            var handler = view.gameObject.AddComponent<CardDragHandler>();
            handler.Bind(view);
            handler.Started += BeginBoardDrag;
            handler.Moved += MoveBoardDrag;
            handler.Ended += EndBoardDrag;
            handler.enabled = false;
        }

        private void BeginBoardDrag(CardView view, PointerEventData pointer)
        {
            if (battle == null || _combatBusy || boardMenu.activeSelf || boardDragSource != null
                || hand.IsDragging || pointer.button != PointerEventData.InputButton.Left)
                return;

            var card = view.Card;
            bool fromBench = battle.Player.Bench.Contains(card);
            bool fromActive = battle.Player.Active == card;
            bool canSwap = (fromActive || fromBench) && battle.CanRetreat(out _);
            bool canPromote = fromBench && battle.Phase == Phase.Promotion;
            if (card == null || !(canSwap || canPromote))
                return;

            pointer.eligibleForClick = false;
            boardDragSource = view;
            boardDragCard = card;
            boardDragPointer = pointer.pointerId;
            _inspectSourceView = null;
            hand.HideInspectPreview();
            SetHandInput(false);
            ClearDropHighlights();

            if (boardDragGhost == null)
                boardDragGhost = MakeImage("Dragged board card", null, Color.white);
            var source = view.Root;
            var ghost = boardDragGhost.rectTransform;
            Vector3 sourceSize = safeRoot.InverseTransformVector(source.TransformVector(
                new Vector3(source.rect.width, source.rect.height)));
            ghost.anchorMin = ghost.anchorMax = ghost.pivot = new Vector2(0.5f, 0.5f);
            ghost.sizeDelta = new Vector2(sourceSize.x, sourceSize.y);
            ghost.SetAsLastSibling();
            boardDragGhost.sprite = ArtLibrary.GetCardArt(card.ArtResource);
            boardDragGhost.preserveAspect = true;
            boardDragGhost.gameObject.SetActive(true);

            var sourceGroup = view.GetComponent<CanvasGroup>();
            boardDragSourceGroup = sourceGroup != null ? sourceGroup : view.gameObject.AddComponent<CanvasGroup>();
            boardDragSourceAlpha = boardDragSourceGroup.alpha;
            boardDragSourceGroup.alpha *= 0.38f;

            RectTransformUtility.ScreenPointToLocalPointInRectangle(safeRoot, pointer.pressPosition,
                pointer.pressEventCamera, out Vector2 press);
            boardDragOffset = (Vector2)safeRoot.InverseTransformPoint(source.position) - press;
            MoveBoardDrag(view, pointer);
        }

        private void MoveBoardDrag(CardView view, PointerEventData pointer)
        {
            if (view != boardDragSource || pointer.pointerId != boardDragPointer)
                return;

            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(safeRoot, pointer.position,
                pointer.pressEventCamera, out Vector2 position))
                boardDragGhost.rectTransform.anchoredPosition = position + boardDragOffset;

            bool fromActive = view == playerActiveView;
            playerActiveDropRing.gameObject.SetActive(!fromActive);
            for (int i = 0; i < playerBenchDropRings.Length; i++)
                playerBenchDropRings[i].gameObject.SetActive(fromActive && i < battle.Player.Bench.Count);
        }

        private void EndBoardDrag(CardView view, PointerEventData pointer)
        {
            if (view != boardDragSource || pointer.pointerId != boardDragPointer)
                return;

            var card = boardDragCard;
            bool fromActive = view == playerActiveView;
            Vector2 position = pointer.position;
            bool canDrop = !_combatBusy && !boardMenu.activeSelf && view.Card == card;
            CancelBoardDrag();
            if (!canDrop)
                return;

            boardDroppedCard = card;
            try
            {
                if (fromActive)
                {
                    for (int i = 0; i < battle.Player.Bench.Count; i++)
                    {
                        if (!IsInside(playerBenchSlots[i], position))
                            continue;

                        battle.RetreatTo(battle.Player.Bench[i]);
                        return;
                    }
                }
                else if (IsInside(playerActiveSlot, position))
                {
                    if (battle.Phase == Phase.Promotion)
                        battle.PromotePlayer(card);
                    else
                        battle.RetreatTo(card);
                }
            }
            finally
            {
                boardDroppedCard = null;
            }
        }

        private void CancelBoardDrag()
        {
            if (boardDragSource == null)
                return;
            if (boardDragSourceGroup != null)
                boardDragSourceGroup.alpha = boardDragSourceAlpha;
            if (boardDragGhost != null)
                boardDragGhost.gameObject.SetActive(false);
            boardDragSource = null;
            boardDragCard = null;
            boardDragSourceGroup = null;
            SetHandInput(!_combatBusy);
            ClearDropHighlights();
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused)
                CancelBoardDrag();
        }

        private void BuildFigmaBackplate()
        {
            var outside = MakeImage("Surround", null, new Color32(22, 16, 33, 255), canvasRt);
            StretchFull(outside.rectTransform);
            outside.rectTransform.SetAsFirstSibling();
            playmat = MakeImage("Figma playmat", null, Color.white);
            StretchFull(playmat.rectTransform);
            divider = MakeImage("Center line", null, ZoneLine);
        }

        private void BuildFigmaBoardHud()
        {
            playerDiscardZone = BuildDiscard("Player Discard", "Buang", out playerDiscardArt);
            botDiscardZone = BuildDiscard("Opponent Discard", "", out botDiscardArt);
            playerDeckZone = Node("Player Deck Zone", 0f, 0.5f, new Vector2(144f, 201f));
            botDeckZone = Node("Opponent Deck Zone", 0f, 0.5f, new Vector2(144f, 201f));
            MakeFigmaZone(playerDeckZone, "Ambil", 18f, out _);
            MakeFigmaZone(botDeckZone, "", 18f, out _);
            playerDeckZone.SetSiblingIndex(2);
            botDeckZone.SetSiblingIndex(2);

            BuildEnergy(Element.Dark, out playerEnergySockets, out playerEnergyTokens);
            BuildEnergy(Element.Fire, out botEnergySockets, out botEnergyTokens);
            playerStaminaRoot = Node("Player energy effects", 0f, 0.5f, Vector2.one);
            botStaminaRoot = Node("Opponent energy effects", 0f, 0.5f, Vector2.one);
            playerPips = BuildFigmaScore("Player score");
            botPips = BuildFigmaScore("Opponent score");

            settingsButton = BoardHotspot("Pengaturan", () => OpenBoardMenu(false));
            pauseButton = BoardHotspot("Jeda", () => OpenBoardMenu(true));

            statusPill = MakeImage("Status", UiSpriteFactory.Rounded, ControlFill);
            statusPill.type = Image.Type.Sliced;
            statusText = MakeText("Message", statusPill.rectTransform, 17f, ZoneText, TextAlignmentOptions.Center);
            Stretch(statusText.rectTransform, 10f, 2f, 10f, 2f);
            statusText.enableAutoSizing = true;
            statusText.fontSizeMin = 12f;
            statusText.fontSizeMax = 17f;

            turnPillBg = MakeImage("Turn", UiSpriteFactory.Rounded, ControlFill);
            turnPillBg.type = Image.Type.Sliced;
            turnPillText = MakeText("Phase", turnPillBg.rectTransform, 13f, ZoneText, TextAlignmentOptions.Center, bold: true);
            Stretch(turnPillText.rectTransform, 5f, 1f, 5f, 1f);

            BuildEndTurnButton();
        }

        private void BuildEndTurnButton()
        {
            endBtn = BoardButton("Akhiri giliran", "AKHIRI GILIRAN", () =>
            {
                if (battle.Phase == Phase.Setup)
                    battle.FinishSetup();
                else
                    battle.EndPlayerTurn();
            }, out endButtonLabel);
            var edge = endBtn.image;
            var colors = endBtn.colors;
            colors.normalColor = new Color32(157, 69, 73, 242);
            colors.highlightedColor = new Color32(199, 99, 96, 255);
            colors.selectedColor = colors.highlightedColor;
            colors.pressedColor = new Color32(132, 53, 57, 255);
            colors.disabledColor = new Color32(102, 63, 69, 220);
            endBtn.colors = colors;

            endTurnFace = MakeImage("End turn fill", UiSpriteFactory.Rounded, new Color32(89, 30, 33, 252), edge.rectTransform);
            endTurnFace.type = Image.Type.Sliced;
            endTurnFace.rectTransform.SetAsFirstSibling();
            endButtonLabel.color = Color.white;
            endButtonLabel.enableWordWrapping = false;
        }

        private RectTransform BuildDiscard(string name, string label, out Image art)
        {
            var zone = Node(name, 0f, 0.5f, new Vector2(144f, 201f));
            MakeFigmaZone(zone, label, 18f, out _);
            art = MakeImage("Top discarded card", null, Color.white, zone);
            art.preserveAspect = true;
            Stretch(art.rectTransform, 9f, 9f, 9f, 9f);
            return zone;
        }

        private void MakeFigmaZone(RectTransform zone, string label, float size, out TMP_Text text)
        {
            var frame = MakeImage("Zone border", UiSpriteFactory.BoardZone, ZoneLine, zone);
            frame.type = Image.Type.Sliced;
            StretchFull(frame.rectTransform);
            text = MakeText("Zone label", frame.rectTransform, size, ZoneText, TextAlignmentOptions.Center, bold: true);
            StretchFull(text.rectTransform);
            text.text = label;
        }

        private void BuildEnergy(Element element, out Image[] sockets, out Image[] tokens)
        {
            sockets = new Image[BattleRules.EnergyCap];
            tokens = new Image[BattleRules.EnergyCap];
            for (int i = 0; i < tokens.Length; i++)
            {
                sockets[i] = MakeImage(element + " energy socket " + i, UiSpriteFactory.Ring, Color.white);
                tokens[i] = MakeImage(element + " energy " + i, ArtLibrary.GetElement(element), Color.white);
            }
        }

        private Image[] BuildFigmaScore(string name)
        {
            var pips = new Image[BattleRules.PointsToWin];
            for (int i = 0; i < pips.Length; i++)
                pips[i] = MakeImage(name + " " + (i + 1), UiSpriteFactory.Circle, ColPlayerPipEmpty);
            return pips;
        }

        private Button BoardHotspot(string label, Action action)
        {
            var hit = MakeImage(label, UiSpriteFactory.Circle, Color.white);
            hit.raycastTarget = true;
            var button = hit.gameObject.AddComponent<Button>();
            button.targetGraphic = hit;
            var colors = button.colors;
            colors.normalColor = Color.clear;
            colors.highlightedColor = new Color(1f, 1f, 1f, 0.16f);
            colors.selectedColor = colors.highlightedColor;
            colors.pressedColor = new Color(1f, 1f, 1f, 0.30f);
            button.colors = colors;
            hit.canvasRenderer.SetColor(Color.clear);
            button.onClick.AddListener(() => action());
            return button;
        }

        private Button BoardButton(string name, string label, Action action, out TMP_Text text, Transform parent = null)
        {
            var image = MakeImage(name, UiSpriteFactory.Rounded, Color.white, parent);
            image.type = Image.Type.Sliced;
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var colors = button.colors;
            colors.normalColor = ControlFill;
            colors.highlightedColor = new Color32(100, 67, 139, 255);
            colors.pressedColor = new Color32(75, 47, 116, 255);
            colors.selectedColor = colors.highlightedColor;
            colors.disabledColor = new Color32(33, 25, 49, 185);
            button.colors = colors;
            text = MakeText("Label", image.transform, 17f, ZoneText, TextAlignmentOptions.Center, bold: true);
            text.enableAutoSizing = true;
            text.fontSizeMin = 12f;
            text.fontSizeMax = 17f;
            text.text = label;
            Stretch(text.rectTransform, 5f, 1f, 5f, 1f);
            button.onClick.AddListener(() => action());
            return button;
        }

        private void UpdateBoardLayout()
        {
            Vector2 available = safeViewport.rect.size;
            if (available.x <= 0f || available.y <= 0f)
                return;
            var next = BattleBoardLayout.ForAspect(available.x / available.y);
            float factor = BoardHeight / next.Size.y;
            Vector2 design = next.Size * factor;
            float fit = Mathf.Min(available.x / design.x, available.y / design.y);
            safeRoot.localScale = new Vector3(fit, fit, 1f);
            if (ReferenceEquals(next, boardLayout))
                return;

            CancelBoardDrag();
            boardLayout = next;
            safeRoot.sizeDelta = design;
            playmat.sprite = ArtLibrary.GetPlaymat(next.Name);
            bool desktop = next.Size.x > next.Size.y;
            float lineInset = desktop ? 0f : next.Size.x * 0.02f;
            Put(divider.rectTransform, new Rect(lineInset, next.Divider - 1,
                next.Size.x - lineInset * 2f, next.Size.y * 0.003f));
            AlignZones(next.BotZones, botActiveView.Root.parent as RectTransform, botBenchSlots, botDeckZone,
                botDeckStack, botDiscardZone);
            AlignZones(next.PlayerZones, playerActiveSlot, playerBenchSlots, playerDeckZone,
                playerDeckStack, playerDiscardZone);
            Color lavender = new Color32(183, 141, 255, 151);
            Color gold = new Color32(255, 227, 138, 183);
            AlignEnergy(next.PlayerEnergy, playerEnergySockets, playerEnergyTokens, playerStaminaRoot, playerPips,
                desktop ? gold : lavender);
            AlignEnergy(next.BotEnergy, botEnergySockets, botEnergyTokens, botStaminaRoot, botPips,
                next.Name == "Phone" ? gold : lavender);
            Put((RectTransform)settingsButton.transform, next.Settings);
            Put((RectTransform)pauseButton.transform, next.Pause);

            float width = next.HandCardWidth * factor;
            hand.SetBoardFan(width, next.HandSpread * factor);
            botHandFan.SetBoardFan(width, next.HandSpread * factor);
            Put((RectTransform)hand.transform, Center(next.PlayerHand, next.HandSpread, next.HandCardWidth * 1.4f));
            Put((RectTransform)botHandFan.transform, Center(next.BotHand, next.HandSpread, next.HandCardWidth * 1.4f));

            AlignActionControls();
            FitInspectPanel();
            FitGameOver();
        }

        private void AlignZones(Rect[] zones, RectTransform active, RectTransform[] bench,
            RectTransform deck, RectTransform stack, RectTransform discard)
        {
            FitZone(active, zones[0], new Vector2(144f, 201f));
            for (int i = 0; i < bench.Length; i++)
                FitZone(bench[i], zones[i + 1], new Vector2(144f, 201f));
            FitZone(deck, zones[4], new Vector2(144f, 201f));
            FitZone(stack, zones[4], new Vector2(140f, 190f));
            FitZone(discard, zones[5], new Vector2(144f, 201f));
        }

        private void FitZone(RectTransform target, Rect zone, Vector2 builtSize)
        {
            Put(target, zone);
            float ratio = BoardHeight / boardLayout.Size.y;
            target.sizeDelta = builtSize;
            target.localScale = new Vector3(zone.width * ratio / builtSize.x, zone.height * ratio / builtSize.y, 1f);
        }

        private void AlignEnergy(Vector2[] positions, Image[] sockets, Image[] tokens, RectTransform fx, Image[] score, Color ringColor)
        {
            float diameter = boardLayout.EnergyDiameter;
            for (int i = 0; i < positions.Length; i++)
            {
                sockets[i].color = ringColor;
                Put(sockets[i].rectTransform, Center(positions[i], diameter, diameter));
                Put(tokens[i].rectTransform, Center(positions[i], diameter * 0.85f, diameter * 0.85f));
            }
            Put(fx, Center(positions[0], diameter, diameter));
            float x = positions[0].x - diameter * 0.33f;
            float y = positions[0].y + diameter * 0.8f;
            for (int i = 0; i < score.Length; i++)
                Put(score[i].rectTransform, Center(new Vector2(x + i * diameter * 0.33f, y),
                    diameter * 0.17f, diameter * 0.17f));
        }

        private void AlignActionControls()
        {
            float w = boardLayout.Size.x;
            float line = boardLayout.Divider;
            float pixel = boardLayout.Size.y / BoardHeight;
            float statusWidth = Mathf.Min(w * 0.61f, 425f * pixel);
            float statusHeight = 28f * pixel;
            Put(statusPill.rectTransform, Center(new Vector2(w / 2f, line), statusWidth, statusHeight));
            Put(turnPillBg.rectTransform, Center(new Vector2(w / 2f, line - statusHeight * 0.96f),
                150f * pixel, 19f * pixel));

            var end = boardLayout.EndTurn;
            Put((RectTransform)endBtn.transform, end);
            float buttonHeight = end.height / pixel;
            float edge = buttonHeight * 0.065f;
            endBtn.image.pixelsPerUnitMultiplier = 48f / buttonHeight;
            endTurnFace.pixelsPerUnitMultiplier = 48f / (buttonHeight - 2f * edge);
            Stretch(endTurnFace.rectTransform, edge, edge, edge, edge);
            endButtonLabel.fontSizeMin = 9f;
            float labelHeight = boardLayout.Name == "Phone" ? 0.355f : 0.36f;
            endButtonLabel.fontSizeMax = buttonHeight * labelHeight;
        }

        private void BuildAttackMenu()
        {
            var backdrop = MakeImage("Pilih serangan", null, new Color32(15, 10, 25, 170));
            attackMenu = backdrop.gameObject;
            StretchFull(backdrop.rectTransform);
            backdrop.raycastTarget = true;
            var dismiss = attackMenu.AddComponent<Button>();
            dismiss.transition = Selectable.Transition.None;
            dismiss.onClick.AddListener(CloseAttackMenu);

            var canvas = attackMenu.AddComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = 4400;
            attackMenu.AddComponent<GraphicRaycaster>();

            var panel = MakeChildImage(backdrop.rectTransform, "Serangan", UiSpriteFactory.Rounded,
                ControlFill, Vector2.zero, new Vector2(340f, 242f));
            panel.type = Image.Type.Sliced;
            panel.raycastTarget = true;
            var heading = MakeText("Heading", panel.transform, 24f, ZoneText, TextAlignmentOptions.Center, bold: true);
            heading.text = "Pilih serangan";
            PlaceCenter(heading.rectTransform, new Vector2(0f, 82f), new Vector2(300f, 46f));

            primaryAttack = BoardButton("Serangan pertama", "", () => UseAttack(0), out primaryAttackLabel, panel.transform);
            alternateAttack = BoardButton("Serangan kedua", "", () => UseAttack(1), out alternateAttackLabel, panel.transform);
            var cancel = BoardButton("Batal", "Batal", CloseAttackMenu, out _, panel.transform);
            PlaceCenter((RectTransform)primaryAttack.transform, new Vector2(0f, 25f), new Vector2(270f, 46f));
            PlaceCenter((RectTransform)alternateAttack.transform, new Vector2(0f, -28f), new Vector2(270f, 46f));
            PlaceCenter((RectTransform)cancel.transform, new Vector2(0f, -82f), new Vector2(134f, 39f));
            CloseAttackMenu();
        }

        private void OpenAttackMenu(CardInstance card)
        {
            if (battle.Phase != Phase.PlayerTurn || card.Battle == null)
                return;

            var fighter = card.Battle;
            bool canUseFirst = battle.CanAttack(0, out string reason);
            bool hasSecond = fighter.HasAttack(1);
            bool canUseSecond = hasSecond && battle.CanAttack(1, out _);
            if (!canUseFirst && !canUseSecond)
            {
                battle.PostLocalStatus(reason);
                return;
            }

            _inspectSourceView = null;
            hand.HideInspectPreview();
            primaryAttackLabel.text = hasSecond
                ? $"{fighter.SkillDamage(0)} damage · {fighter.SkillCost(0)} energi"
                : $"Serang · {fighter.SkillCost(0)} energi";
            primaryAttack.interactable = canUseFirst;
            alternateAttack.gameObject.SetActive(hasSecond);
            alternateAttack.interactable = canUseSecond;
            if (hasSecond)
                alternateAttackLabel.text = $"{fighter.SkillDamage(1)} damage · {fighter.SkillCost(1)} energi";
            attackMenu.SetActive(true);
        }

        private void UseAttack(int skill)
        {
            CloseAttackMenu();
            battle.Attack(skill);
        }

        private void CloseAttackMenu()
        {
            if (attackMenu != null)
                attackMenu.SetActive(false);
        }

        private static Rect Center(Vector2 center, float width, float height)
            => new Rect(center.x - width / 2f, center.y - height / 2f, width, height);

        private void Put(RectTransform rt, Rect rect)
        {
            Vector2 point = rect.center;
            rt.anchorMin = rt.anchorMax = new Vector2(point.x / boardLayout.Size.x, 1f - point.y / boardLayout.Size.y);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = rect.size * (BoardHeight / boardLayout.Size.y);
        }

        private void RefreshDiscards()
        {
            ShowTopDiscard(playerDiscardArt, battle.Player);
            ShowTopDiscard(botDiscardArt, battle.Bot);
        }

        private static void ShowTopDiscard(Image image, PlayerState owner)
        {
            image.enabled = owner.Discard.Count > 0;
            image.sprite = image.enabled
                ? ArtLibrary.GetCardArt(owner.Discard[owner.Discard.Count - 1].ArtResource)
                : null;
        }

        private void BuildBoardMenu()
        {
            var dim = MakeImage("Battle menu", null, new Color32(15, 10, 25, 210));
            boardMenu = dim.gameObject;
            dim.raycastTarget = true;
            var canvas = boardMenu.AddComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = 4500;
            boardMenu.AddComponent<GraphicRaycaster>();
            StretchFull(dim.rectTransform);

            var panel = MakeChildImage(dim.rectTransform, "Menu", UiSpriteFactory.Rounded,
                ControlFill, Vector2.zero, new Vector2(442f, 380f));
            panel.type = Image.Type.Sliced;
            boardMenuTitle = MakeText("Header", panel.transform, 33f, ZoneText, TextAlignmentOptions.Center, bold: true);
            PlaceCenter(boardMenuTitle.rectTransform, new Vector2(0f, 136f), new Vector2(360f, 52f));
            boardMenuRules = MakeText("Match information", panel.transform, 20f, ZoneText, TextAlignmentOptions.Center);
            PlaceCenter(boardMenuRules.rectTransform, new Vector2(0f, 37f), new Vector2(356f, 130f));
            var resume = BoardButton("Lanjutkan", "Lanjutkan", CloseBoardMenu, out _, panel.transform);
            var restart = BoardButton("Main ulang", "Mulai ulang", () => starter.Restart(), out _, panel.transform);
            PlaceCenter((RectTransform)resume.transform, new Vector2(0f, -64f), new Vector2(252f, 43f));
            PlaceCenter((RectTransform)restart.transform, new Vector2(0f, -117f), new Vector2(252f, 43f));
            boardMenu.SetActive(false);
        }

        private void OpenBoardMenu(bool pause)
        {
            if (battle == null || battle.Phase == Phase.GameOver)
                return;
            CancelBoardDrag();
            CloseAttackMenu();
            hand.HideInspectPreview();
            boardMenuTitle.text = pause ? "Permainan dijeda" : "Pengaturan";
            boardMenuRules.text = $"Skor  {battle.Player.Points} – {battle.Bot.Points}\n" +
                "Menang dengan 3 poin atau saat lawan kehabisan karakter.";
            boardMenu.SetActive(true);
            bot.IsPaused = true;
        }

        private void CloseBoardMenu()
        {
            if (boardMenu != null)
                boardMenu.SetActive(false);
            if (bot != null)
                bot.IsPaused = false;
        }

        private void FitGameOver()
        {
            if (overOverlay == null)
                return;
            float factor = Mathf.Min(1f, (safeRoot.sizeDelta.x - 28f) / 820f);
            overContent.localScale = Vector3.one * factor;
        }
    }
}
