using System;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Ked.Samples.UI
{
    public sealed class ArtworkDialog : ClassicDialog, IPointerClickHandler
    {
        [SerializeField] private Image art;
        [SerializeField] private TMP_Text missing;
        [SerializeField] private GameObject controls;
        [SerializeField] private TMP_Text counter;
        [SerializeField] private Button previous, next, hide, close;

        private ArchiveEntry[] _pictures;
        private int _index;
        private Action<ArchiveEntry> _viewed;

        // 그림의 수명은 ProjectPictures가 소유한다. 목록을 넘길 때 누락된 파일은 빈 화면으로 표시한다.
        internal static Sprite Picture(string relative)
        {
            if (string.IsNullOrWhiteSpace(relative)) return null;
            string path = ProjectPictures.Files.FirstOrDefault(file =>
                file.Equals(relative, StringComparison.OrdinalIgnoreCase));
            return path == null ? null : ProjectPictures.ResolveFile(path);
        }

        public void Present(ArchiveEntry[] items, int start, bool english, Action<ArchiveEntry> viewed, Action back)
        {
            if (items == null || start < 0 || start >= items.Length || items[start]?.Unlocked != true)
            {
                back();
                return;
            }

            English = english;
            _pictures = items.Where(entry => entry?.Unlocked == true).ToArray();
            _index = Array.IndexOf(_pictures, items[start]);
            _viewed = viewed;
            controls.SetActive(true);
            missing.text = T("그림을 불러올 수 없습니다.", "Artwork unavailable.");
            Bind(close, T("앨범으로", "Album"), () => back());
            Bind(previous, T("이전 그림", "Previous"), () => Turn(-1));
            Bind(next, T("다음 그림", "Next"), () => Turn(1));
            Bind(hide, T("조작 숨기기", "Hide controls"), ToggleControls);
            OnClose(() =>
            {
                _pictures = null;
                _viewed = null;
                art.sprite = null;
            });
            Refresh();
            KedUIUtil.Focus(close);
            _viewed?.Invoke(_pictures[_index]);
        }

        private void Refresh()
        {
            var current = _pictures[_index];
            Open(current.Title);
            art.sprite = Picture(current.Picture);
            art.enabled = art.sprite != null;
            missing.gameObject.SetActive(!art.enabled);
            counter.text = $"{_index + 1:00} / {_pictures.Length:00}";
            KedUIUtil.SetButton(previous, _pictures.Length > 1, _index > 0);
            KedUIUtil.SetButton(next, _pictures.Length > 1, _index < _pictures.Length - 1);
        }

        private void Turn(int step)
        {
            if (_index + step < 0 || _index + step >= _pictures.Length) return;
            _index += step;
            Refresh();
            if (controls.activeSelf && KedUIUtil.CurrentFocus() == null)
                KedUIUtil.Focus(step > 0 ? previous : next);
            _viewed?.Invoke(_pictures[_index]);
        }

        private void ToggleControls()
        {
            controls.SetActive(!controls.activeSelf);
            KedUIUtil.Focus(controls.activeSelf ? hide : null);
        }

        public void OnPointerClick(PointerEventData e)
        {
            if (e.button == PointerEventData.InputButton.Left) ToggleControls();
        }

        private void Update()
        {
            if (_pictures == null || !Application.isFocused) return;
            if (Input.GetKeyDown(KeyCode.H)) ToggleControls();
            if (Input.GetKeyDown(KeyCode.PageUp)) Turn(-1);
            else if (Input.GetKeyDown(KeyCode.PageDown)) Turn(1);
        }
    }
}
