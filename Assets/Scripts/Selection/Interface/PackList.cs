using System;
using System.Collections.Generic;
using System.Linq;
using ArcCreate.SceneTransition;
using ArcCreate.Storage;
using ArcCreate.Storage.Data;
using ArcCreate.Utility.Animation;
using ArcCreate.Utility.InfiniteScroll;
using Cysharp.Threading.Tasks;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ArcCreate.Selection.Interface
{
    public class PackList : MonoBehaviour
    {
        private static bool lastWasInPackList = true;

        [SerializeField] private StorageData storageData;
        [SerializeField] private InfiniteScroll scroll;
        [SerializeField] private GameObject packCellPrefab;
        [SerializeField] private float packCellSize;
        [SerializeField] private float autoScrollDuration = 0.3f;
        [SerializeField] private ScriptedAnimator packListAnimator;
        [SerializeField] private ScriptedAnimator levelListAnimator;
        [SerializeField] private ScriptedAnimator hideUIAnimator;
        [SerializeField] private Transform listButtonsParent;
        [SerializeField] private Transform packButtonsParent;
        [SerializeField] private CanvasGroup packListCanvasGroup;
        [SerializeField] private Button backToPackListButton;
        [SerializeField] private Button allSongsPack;
        [SerializeField] private Button remotePack;
        [SerializeField] private Button loadChartsPack;
        private Pool<Cell> packCellPool;
        private Tween scrollTween;

        public void BackToPackList()
        {
            Services.Select.ClearSelection();
            packListAnimator.Show();
            levelListAnimator.Hide();
            packButtonsParent.SetAsLastSibling();
            packListCanvasGroup.interactable = true;
            packListCanvasGroup.blocksRaycasts = true;
            lastWasInPackList = true;
        }

        private void Awake()
        {
            packCellPool = Pools.New<Cell>("PackCell", packCellPrefab, scroll.transform, 5);

            storageData.OnStorageChange += RebuildList;
            storageData.OnSwitchToGameplayScene += HideUI;
            storageData.SelectedPack.OnValueChange += OnSelectedPack;
            backToPackListButton.onClick.AddListener(BackToPackList);
            allSongsPack.onClick.AddListener(SelectAllSongsPack);
            remotePack.onClick.AddListener(SwitchToRemoteScene);
            loadChartsPack.onClick.AddListener(OpenChartPicker);
            storageData.OnSwitchToGameplaySceneException += OnGameplayException;

            if (!Application.isMobilePlatform)
            {
                AddEditorTile();
            }

            if (storageData.IsLoaded)
            {
                RebuildList();
            }

            if (lastWasInPackList)
            {
                StartupAnimation().Forget();
            }
            else
            {
                OnSelectedPack(storageData.SelectedPack.Value);
            }
        }

        private async UniTask StartupAnimation()
        {
            Settings.SelectionSortPackStrategy.OnValueChanged.AddListener(OnSortChange);
            hideUIAnimator.HideImmediate();
            packListAnimator.HideImmediate();
            await UniTask.DelayFrame(2);
            Services.Select.ClearSelection();
            packListAnimator.Show();
            hideUIAnimator.Show();
            levelListAnimator.HideImmediate();
            packListCanvasGroup.interactable = true;
            packListCanvasGroup.blocksRaycasts = true;
            lastWasInPackList = true;
        }

        private void OnDestroy()
        {
            Pools.Destroy<Cell>("PackCell");

            Settings.SelectionSortPackStrategy.OnValueChanged.RemoveListener(OnSortChange);
            storageData.OnStorageChange -= RebuildList;
            storageData.OnSwitchToGameplayScene -= HideUI;
            storageData.SelectedPack.OnValueChange -= OnSelectedPack;
            backToPackListButton.onClick.RemoveListener(BackToPackList);
            allSongsPack.onClick.RemoveListener(SelectAllSongsPack);
            remotePack.onClick.RemoveListener(SwitchToRemoteScene);
            loadChartsPack.onClick.RemoveListener(OpenChartPicker);
            storageData.OnSwitchToGameplaySceneException -= OnGameplayException;
        }

        private void OnSortChange(string arg0) => RebuildList();

        // Desktop only. Clones a menu tile so the editor entry matches the others,
        // then splits the left column into one row per tile.
        private void AddEditorTile()
        {
            Button editorTile = Instantiate(loadChartsPack, loadChartsPack.transform.parent);
            editorTile.name = "ChartEditor";
            editorTile.onClick = new Button.ButtonClickedEvent();
            editorTile.onClick.AddListener(OpenEditor);

            // Stop the translation component putting the old label back
            foreach (var component in editorTile.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (component.GetType().Name.StartsWith("I18n"))
                {
                    DestroyImmediate(component);
                }
            }

            foreach (var label in editorTile.GetComponentsInChildren<TMP_Text>(true))
            {
                label.text = "Chart Editor";
            }

            // Top to bottom
            var column = new List<RectTransform>();
            foreach (Transform child in loadChartsPack.transform.parent)
            {
                var rect = child as RectTransform;
                if (child != editorTile.transform
                 && child.gameObject.activeSelf
                 && child.GetComponent<Button>() != null
                 && Mathf.Approximately(rect.anchorMin.x, ((RectTransform)loadChartsPack.transform).anchorMin.x))
                {
                    column.Add(rect);
                }
            }

            column.Sort((a, b) => b.anchorMin.y.CompareTo(a.anchorMin.y));
            RectTransform top = column[0];
            RectTransform bottom = column[column.Count - 1];
            var topEdge = new Vector2(top.anchorMax.y, top.offsetMax.y);
            var bottomEdge = new Vector2(bottom.anchorMin.y, bottom.offsetMin.y);
            column.Add((RectTransform)editorTile.transform);

            const float gap = 5;
            for (int i = 0; i < column.Count; i++)
            {
                Vector2 upper = Vector2.Lerp(topEdge, bottomEdge, (float)i / column.Count);
                Vector2 lower = Vector2.Lerp(topEdge, bottomEdge, (float)(i + 1) / column.Count);
                RectTransform rect = column[i];
                rect.anchorMin = new Vector2(rect.anchorMin.x, lower.x);
                rect.anchorMax = new Vector2(rect.anchorMax.x, upper.x);
                rect.offsetMin = new Vector2(rect.offsetMin.x, lower.y + (gap / 2));
                rect.offsetMax = new Vector2(rect.offsetMax.x, upper.y - (gap / 2));
            }
        }

        private void OpenEditor()
        {
            var manager = SceneTransitionManager.Instance;
            if (!manager.IsTransitioning)
            {
                manager.SetTransition(null);
                manager.SwitchScene(SceneNames.ComposeScene).Forget();
            }
        }

        private void SelectAllSongsPack()
        {
            storageData.SelectedPack.Value = null;
        }

        private void OnGameplayException(Exception e)
        {
            ShowUI();
        }

        private void ShowUI()
        {
            if (lastWasInPackList)
            {
                packListAnimator.Show();
            }
            else
            {
                levelListAnimator.Show();
            }

            hideUIAnimator.Show();
            new TransitionSequence()
                .AddTransition(new TriangleTileTransition())
                .Show().Forget();
        }

        private void HideUI()
        {
            if (packListAnimator.IsShown)
            {
                packListAnimator.Hide();
            }

            if (levelListAnimator.IsShown)
            {
                levelListAnimator.Hide();
            }

            hideUIAnimator.Hide();
        }

        private void SwitchToRemoteScene()
        {
            Services.Select.ClearSelection();
            HideUI();
            TransitionSequence sequence = new TransitionSequence()
                .OnBoth()
                .AddTransition(new TriangleTileTransition())
                .AddTransition(new DecorationTransition());
            SceneTransitionManager.Instance.SetTransition(sequence);
            SceneTransitionManager.Instance.SwitchScene(SceneNames.RemoteScene).Forget();
        }

        private void OpenChartPicker()
        {
            storageData.NotifyOpenFilePicker();
        }

        private void OnSelectedPack(PackStorage pack)
        {
            if (pack?.Levels?.Count == 0)
            {
                return;
            }

            Services.Select.ClearSelection();
            packListAnimator.Hide();
            levelListAnimator.Show();
            listButtonsParent.SetAsLastSibling();
            packListCanvasGroup.interactable = false;
            packListCanvasGroup.blocksRaycasts = false;
            lastWasInPackList = false;
        }

        private void RebuildList()
        {
            List<PackStorage> packs = storageData.GetAllPacks().ToList();
            ISortPackStrategy sortPack = GetSortPackStrategy(Settings.SelectionSortPackStrategy.Value);
            List<PackCellData> data = new List<PackCellData>();

            foreach (var pack in packs)
            {
                data.Add(new PackCellData
                {
                    PackStorage = pack,
                    Pool = packCellPool,
                    Size = packCellSize,
                });
            }

            scroll.SetData(sortPack.Sort(data).ToList<CellData>());
            FocusOnPack(storageData.SelectedPack.Value);
        }

        private ISortPackStrategy GetSortPackStrategy(string value)
        {
            switch(value)
            {
                case SortPackByName.Typename:
                    return new SortPackByName();
                case SortPackByPublisher.Typename:
                    return new SortPackByPublisher();
                case SortPackByAddedDate.Typename:
                    return new SortPackByAddedDate();
                default:
                    return new SortPackByName();
            }
        }

        private void FocusOnPack(PackStorage pack)
        {
            float scrollFrom = scroll.Value;
            float scrollTo = 0;
            if (pack != null)
            {
                for (int i = 0; i < scroll.Data.Count; i++)
                {
                    CellData data = scroll.Data[i];
                    if (data is PackCellData packCell && packCell.PackStorage.Id == pack.Id)
                    {
                        scrollTo = scroll.Hierarchy[i].ValueToCenterCell;
                        break;
                    }
                }

                scrollTween?.Kill();
                scrollTween = DOTween.To((float val) => scroll.Value = val, scrollFrom, scrollTo, autoScrollDuration).SetEase(Ease.OutExpo);
            }
        }
    }
}