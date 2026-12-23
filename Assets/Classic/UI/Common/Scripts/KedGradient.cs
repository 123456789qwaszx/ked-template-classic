using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Ked.Samples.UI
{
    /// <summary>
    /// 이미지의 꼭짓점에 그라디언트를 입힌다. 가로 방향이면 왼쪽이 bottom, 오른쪽이 top이다.
    /// 이미지 위에 얹는 메시 효과라 늘려도 계단이 생기지 않는다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class KedGradient : BaseMeshEffect
    {
        [SerializeField] private Color top = new(0.075f, 0.149f, 0.231f, 0.333f);
        [SerializeField] private Color bottom = new(0.075f, 0.149f, 0.231f, 0f);
        [SerializeField] private bool horizontal;

        private readonly List<UIVertex> _vertices = new();

        public void SetColors(Color topColor, Color bottomColor)
        {
            top = topColor;
            bottom = bottomColor;

            if (graphic != null)
                graphic.SetVerticesDirty();
        }

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive() || vh.currentVertCount == 0)
                return;

            _vertices.Clear();
            vh.GetUIVertexStream(_vertices);

            int axis = horizontal ? 0 : 1;
            float start = float.MaxValue;
            float end = float.MinValue;

            for (int i = 0; i < _vertices.Count; i++)
            {
                float position = _vertices[i].position[axis];
                if (position < start) start = position;
                if (position > end) end = position;
            }

            float length = Mathf.Max(0.0001f, end - start);

            for (int i = 0; i < _vertices.Count; i++)
            {
                UIVertex vertex = _vertices[i];
                float t = (vertex.position[axis] - start) / length;
                vertex.color = Color.Lerp(bottom, top, t) * (Color)vertex.color;
                _vertices[i] = vertex;
            }

            vh.Clear();
            vh.AddUIVertexTriangleStream(_vertices);
        }
    }
}
