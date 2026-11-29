using System;
using System.Collections.Generic;
using EarthOL.Combat;
using UnityEngine;
using UnityEngine.UI;

namespace EarthOL.ARCore
{
    /// <summary>战斗结算界面（uGUI 可编辑预制体）。展示战果统计、截图与「重新选择」。</summary>
    public sealed class SettlementUI : MonoBehaviour
    {
        public event Action RestartClicked;

        [SerializeField] Canvas m_Canvas;
        [SerializeField] Image m_Artwork;
        [SerializeField] Image m_YouWin;
        [SerializeField] RawImage m_Photo;
        [SerializeField] Text m_Status;
        [SerializeField] Text m_Stats;
        [SerializeField] Text m_Summary;
        [SerializeField] Button m_RestartButton;

        static readonly Color Cream = new Color(.984f, .961f, .910f, 1f);
        static readonly Color Accent = new Color(.906f, .216f, .369f, 1f);
        static readonly Color PhotoBg = new Color(.07f, .08f, .10f, 1f);

        public bool IsBuilt => m_Canvas != null;

        public void BuildUi()
        {
            m_Canvas = EarthOL.Account.AccountUIBuilder.CreateCanvas("SettlementCanvas", 400);
            m_Canvas.transform.SetParent(transform, false);
            var root = EarthOL.Account.AccountUIBuilder.CreateStretchedRoot(m_Canvas.transform, "Root");

            m_Artwork = EarthOL.Account.AccountUIBuilder.CreateArtworkBackground(root, "Artwork", "07-result");

            var winGo = new GameObject("YouWin", typeof(RectTransform));
            winGo.transform.SetParent(root, false);
            m_YouWin = winGo.AddComponent<Image>();
            var winSprite = EarthOL.Account.AccountUIBuilder.LoadUISprite("youwin");
            if (winSprite != null) { m_YouWin.sprite = winSprite; m_YouWin.preserveAspect = true; m_YouWin.color = Color.white; }
            else m_YouWin.color = new Color(1f, 1f, 1f, .1f);
            m_YouWin.raycastTarget = false;
            PlaceTop((RectTransform)m_YouWin.transform, -170f, 720f, 200f);

            var photoGo = new GameObject("Photo", typeof(RectTransform));
            photoGo.transform.SetParent(root, false);
            m_Photo = photoGo.AddComponent<RawImage>();
            m_Photo.color = PhotoBg;
            m_Photo.raycastTarget = false;
            PlaceTop((RectTransform)m_Photo.transform, -480f, 760f, 560f);

            m_Status = EarthOL.Account.AccountUIBuilder.CreateText(root, "Status", "人物贴图截图", 28, Cream, TextAnchor.MiddleCenter);
            PlaceTop((RectTransform)m_Status.transform, -1090f, 900f, 60f);
            m_Stats = EarthOL.Account.AccountUIBuilder.CreateText(root, "Stats", "攻击 0 次    最高连击 0\n暴击 0 次    有效伤害 0", 34, Cream, TextAnchor.MiddleCenter);
            PlaceTop((RectTransform)m_Stats.transform, -1180f, 900f, 150f);
            m_Summary = EarthOL.Account.AccountUIBuilder.CreateText(root, "Summary", "", 28, Cream, TextAnchor.MiddleCenter);
            PlaceTop((RectTransform)m_Summary.transform, -1350f, 900f, 80f);

            m_RestartButton = EarthOL.Account.AccountUIBuilder.CreateButton(root, "Restart", "重新选择", 36);
            if (m_RestartButton.targetGraphic is Image restartBg) restartBg.color = Accent;
            EarthOL.Account.AccountUIBuilder.PlaceTopCenter((RectTransform)m_RestartButton.transform, -1620f, 520f, 96f);

            m_Canvas.gameObject.SetActive(true);
        }

        static void PlaceTop(RectTransform rect, float y, float width, float height)
        {
            rect.anchorMin = new Vector2(.5f, 1f);
            rect.anchorMax = new Vector2(.5f, 1f);
            rect.pivot = new Vector2(.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, y);
            rect.sizeDelta = new Vector2(width, height);
        }

        public void Bind()
        {
            if (m_Canvas == null) BuildUi();
            EarthOL.Account.AccountUIBuilder.EnsureEventSystem();
            if (m_RestartButton != null) m_RestartButton.onClick.AddListener(() => RestartClicked?.Invoke());
        }

        public void Show(CombatRound round)
        {
            if (m_Canvas == null) BuildUi();
            m_Canvas.gameObject.SetActive(true);
            Populate(round);
        }

        public void Hide()
        {
            if (m_Canvas != null) m_Canvas.gameObject.SetActive(false);
        }

        void Populate(CombatRound round)
        {
            if (round == null) return;

            if (m_Stats != null)
                m_Stats.text = "攻击 " + round.History.Count + " 次    最高连击 " + round.BestCombo +
                    "\n暴击 " + round.CriticalCount + " 次    有效伤害 " + round.TotalDamage.ToString("0.#");

            var counts = new Dictionary<string, int>();
            foreach (var record in round.History)
            {
                string name = record.Definition.DisplayName + record.Definition.ItemName;
                counts[name] = counts.TryGetValue(name, out int c) ? c + 1 : 1;
            }
            string summary = "";
            foreach (var pair in counts) summary += pair.Key + " ×" + pair.Value + "   ";
            if (m_Summary != null) m_Summary.text = summary;

            var snapshot = round.Snapshot;
            if (m_Photo != null)
            {
                m_Photo.texture = snapshot?.Image;
                m_Photo.color = snapshot?.Image != null ? Color.white : PhotoBg;
            }
            if (m_Status != null)
                m_Status.text = snapshot?.Image == null
                    ? (snapshot?.State == CombatSnapshotState.Failed ? "本回合截图失败" : "本回合暂无截图")
                    : (string.IsNullOrEmpty(snapshot.SavedPath) ? "人物贴图截图 · 保存失败" : "人物贴图截图 · 已保存");
        }
    }
}
