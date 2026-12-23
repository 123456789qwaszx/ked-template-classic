using System;
using System.Collections.Generic;

namespace Ked.Samples.UI
{
    // UIPF와 같은 타입은 한 인스턴스를 재사용한다. 기존 창으로 돌아갈 때 위의 창을 먼저 닫는다.
    public class UIBase { }
    public sealed class UIPresentationSpec { }

    public sealed partial class UIManager
    {
        private readonly Stack<UIBase> _stack = new();
        public readonly ConfirmPanel Confirm = new();
        public readonly NoticePanel Notice = new();
        public UIBase TopPanel => _stack.Count == 0 ? null : _stack.Peek();

        public T PushPanel<T>(UIPresentationSpec spec, Action<T> afterPresented, Action<UIBase> afterClosed)
            where T : UIBase
        {
            UIBase panel = typeof(T) == typeof(ConfirmPanel) ? Confirm : Notice;
            if (_stack.Contains(panel))
            {
                while (TopPanel != panel)
                    PopPanel(afterClosed);
            }
            else
                _stack.Push(panel);
            afterPresented((T)panel);
            return (T)panel;
        }

        public void PushOther(UIBase panel) => _stack.Push(panel);

        public void PopPanel(Action<UIBase> afterClosed = null)
        {
            var panel = _stack.Pop();
            afterClosed?.Invoke(panel);
        }
    }

    public sealed class ConfirmPanel : UIBase
    {
        public enum Question { Save, Overwrite, Load, ReturnToTitle, SkipEpisode, Fork }
        public sealed class Model { public Question Question; public int SlotNumber; }
        public Model Current;
        public event Action<bool> Resolved;
        public int Subscribers => Resolved?.GetInvocationList().Length ?? 0;
        public void Present(Model model) => Current = model;
        public void Answer(bool accept) => Resolved?.Invoke(accept);
    }

    public sealed class NoticePanel : UIBase
    {
        public enum Message { Saved, SaveFailed, LoadFailed, ForkFailed, SkipUnavailable, SavedNeedsRefresh }
        public sealed class Model { public Message Message; public int SlotNumber; }
        public Model Current;
        public event Action Resolved;
        public int Subscribers => Resolved?.GetInvocationList().Length ?? 0;
        public void Present(Model model) => Current = model;
        public void Acknowledge() => Resolved?.Invoke();
    }
}
