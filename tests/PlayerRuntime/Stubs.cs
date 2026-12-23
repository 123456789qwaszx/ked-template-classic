using System;
using System.Collections;
using System.Collections.Generic;

// Unity 실행 없이 시간과 요청을 검사하는 데 필요한 경계만 둔다.
namespace UnityEngine
{
    public class Object { public bool Destroyed; public static void Destroy(Object value) => value.Destroyed = true; }
    // 중첩 열거자를 첫 프레임 대기까지 돈다. 시험이 직접 프레임을 넘긴다.
    public sealed class Coroutine
    {
        private readonly Stack<IEnumerator> _stack = new();
        public IEnumerator Root { get; }
        public Coroutine(IEnumerator routine)
        {
            Root = routine;
            _stack.Push(routine);
        }

        public bool Resume()
        {
            while (_stack.Count > 0)
            {
                IEnumerator top = _stack.Peek();
                if (!top.MoveNext())
                    _stack.Pop();
                else if (top.Current is IEnumerator nested)
                    _stack.Push(nested);
                else
                    return true;
            }
            return false;
        }
    }
    public class MonoBehaviour : Object
    {
        public readonly RectTransform transform = new();
        public readonly GameObject gameObject = new();
        private readonly List<Coroutine> _routines = new();
        public Coroutine StartCoroutine(IEnumerator routine)
        {
            var coroutine = new Coroutine(routine);
            if (!coroutine.Resume()) return null;
            _routines.Add(coroutine);
            return coroutine;
        }
        public void StopCoroutine(Coroutine routine) => _routines.Remove(routine);
        public void StopCoroutine(IEnumerator routine) =>
            _routines.RemoveAll(c => ReferenceEquals(c.Root, routine));
        public void NextFrame()
        {
            foreach (Coroutine coroutine in _routines.ToArray())
                if (!coroutine.Resume()) _routines.Remove(coroutine);
        }
    }

    public class AudioClip : Object { }
    public class AudioSource : Object
    {
        public AudioClip clip;
        public bool loop;
        public float volume;
        public bool isPlaying { get; private set; }
        public void Play() => isPlaying = true;
        public void Stop() => isPlaying = false;
    }

    public static class Mathf
    {
        public static int Max(int a, int b) => Math.Max(a, b);
        public static float Max(float a, float b) => Math.Max(a, b);
        public static float Min(float a, float b) => Math.Min(a, b);
        public static float Abs(float value) => Math.Abs(value);
        public static float Clamp(float value, float min, float max) => Math.Clamp(value, min, max);
        public static float Clamp01(float value) => Math.Clamp(value, 0f, 1f);
        public static float Lerp(float a, float b, float t) => a + (b - a) * Clamp01(t);
    }

    public static class Time { public static double realtimeSinceStartupAsDouble => 0; public static int frameCount { get; set; } = 1; }
    public enum RuntimeInitializeLoadType { SubsystemRegistration }
    public sealed class RuntimeInitializeOnLoadMethodAttribute : Attribute
    {
        public RuntimeInitializeOnLoadMethodAttribute(RuntimeInitializeLoadType type) { }
    }
    public static class Debug
    {
        public static void Log(string message) { }
        public static void LogWarning(string message) { }
        public static void LogError(string message) => throw new Exception(message);
        public static void LogException(Exception exception) => throw new Exception("재생 콜백 오류", exception);
    }
}

// 그림을 고르는 일은 Unity의 StandRequestTests에서 확인한다.
public static class PortraitResolver
{
    public static string NormalizeEmotionCode(string input) => throw new NotSupportedException();
}
