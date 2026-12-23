using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

// TMP 조판 결과와 프레임 경계만 시험에서 주입한다. 페이지 선택과 입력 판정은 실제 PlayLineScroll을 쓴다.
namespace TMPro
{
    public enum TextOverflowModes { Page }
    public struct TMP_PageInfo { public int firstCharacterIndex; }
    public class TMP_TextInfo
    {
        public int characterCount;
        public TMP_PageInfo[] pageInfo = Array.Empty<TMP_PageInfo>();
        public int pageCount => pageInfo.Length;
    }

    public class TMP_Text
    {
        public readonly RectTransform rectTransform = new();
        public readonly TMP_TextInfo textInfo = new();
        public float fontSize;
        public int maxVisibleCharacters, pageToDisplay;
        public bool raycastTarget, enableAutoSizing;
        public TextOverflowModes overflowMode;
        public Vector2 GetPreferredValues(string text) => new Vector2(fontSize, fontSize * 1.45f);
        public void ForceMeshUpdate(bool ignoreActiveState) { }
    }
}

namespace UnityEngine
{
    public sealed class DisallowMultipleComponent : Attribute { }
    public class GameObject { public bool activeSelf; public Action Click; }
    public class RectTransform : GameObject
    {
        public Rect rect = new(0, 0, 960, 160);
        public Vector2 anchorMin, anchorMax, offsetMin, offsetMax, pivot, anchoredPosition, sizeDelta;
    }
    public struct Rect
    {
        public Vector2 size;
        public float height => size.y;
        public Rect(int x, int y, int w, int h) => size = new Vector2(w, h);
    }
    public readonly struct Vector2 : IEquatable<Vector2>
    {
        public readonly float x, y;
        public Vector2(float x, float y) { this.x = x; this.y = y; }
        public static Vector2 zero => default;
        public static Vector2 one => new(1, 1);
        public bool Equals(Vector2 other) => x == other.x && y == other.y;
        public override bool Equals(object obj) => obj is Vector2 other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(x, y);
        public static bool operator ==(Vector2 a, Vector2 b) => a.Equals(b);
        public static bool operator !=(Vector2 a, Vector2 b) => !a.Equals(b);
    }

    public enum KeyCode { Space }
    public static class Input
    {
        public static bool SpaceDown;
        public static bool GetKeyDown(KeyCode key) => key == KeyCode.Space && SpaceDown;
    }

    // 실제 시계에 의존하지 않고 시험에서 다음 프레임을 연다.
    [AsyncMethodBuilder(typeof(FrameTaskBuilder))]
    public readonly struct Awaitable
    {
        private static readonly Queue<TaskCompletionSource> Waiting = new();
        public readonly Task Task;
        public Awaitable(Task task) => Task = task;
        public TaskAwaiter GetAwaiter() => Task.GetAwaiter();
        public static Awaitable NextFrameAsync(CancellationToken token)
        {
            var next = new TaskCompletionSource();
            Waiting.Enqueue(next);
            return new(next.Task.WaitAsync(token));
        }
        public static void Step()
        {
            Time.frameCount++;
            for (int count = Waiting.Count; count > 0; count--)
                Waiting.Dequeue().SetResult();
        }
    }

    public struct FrameTaskBuilder
    {
        private AsyncTaskMethodBuilder _builder;
        public static FrameTaskBuilder Create() => new() { _builder = AsyncTaskMethodBuilder.Create() };
        public Awaitable Task => new(_builder.Task);
        public void SetException(Exception error) => _builder.SetException(error);
        public void SetResult() => _builder.SetResult();
        public void SetStateMachine(IAsyncStateMachine machine) => _builder.SetStateMachine(machine);
        public void Start<T>(ref T machine) where T : IAsyncStateMachine => _builder.Start(ref machine);
        public void AwaitOnCompleted<T, U>(ref T awaiter, ref U machine)
            where T : INotifyCompletion where U : IAsyncStateMachine =>
            _builder.AwaitOnCompleted(ref awaiter, ref machine);
        public void AwaitUnsafeOnCompleted<T, U>(ref T awaiter, ref U machine)
            where T : ICriticalNotifyCompletion where U : IAsyncStateMachine =>
            _builder.AwaitUnsafeOnCompleted(ref awaiter, ref machine);
    }
}

public static class AwaitableTasks
{
    public static Awaitable Completed => new(Task.CompletedTask);
}

namespace UnityEngine.EventSystems
{
    public class PointerEventData
    {
        public enum InputButton { Left, Right }
        public InputButton button;
        public bool eligibleForClick, dragging;
        public Vector2 position, pressPosition, scrollDelta;
    }
    public interface IPointerClickHandler { void OnPointerClick(PointerEventData e); }
    public interface IScrollHandler { void OnScroll(PointerEventData e); }
    public interface IBeginDragHandler { void OnBeginDrag(PointerEventData e); }
    public interface IDragHandler { void OnDrag(PointerEventData e); }
    public interface IEndDragHandler { void OnEndDrag(PointerEventData e); }

    public static class ExecuteEvents
    {
        public static readonly Action<GameObject> pointerClickHandler = target => target.Click?.Invoke();
        public static void Execute(GameObject target, PointerEventData data, Action<GameObject> callback) =>
            callback(target);
    }
}

namespace Ked.Samples.UI
{
    public static class KedUIUtil
    {
        public static void SetActive(GameObject target, bool active)
        {
            if (target != null) target.activeSelf = active;
        }
    }
}
