using UnityEngine;
using UnityEngine.UI;

namespace Pawnshop.Runtime.UI
{
    /// <summary>
    /// 给 UI 特效 Shader 提供每个图形自己的数据，写进顶点的 UV1：
    ///   xy = 顶点在图形矩形里的归一化坐标（0~1）。精灵打进图集后 UV0 只是图集里的一小块，特效要用这个坐标才不会错位；
    ///   zw = 自定义参数（例如显现进度、是否流光）。
    /// 参数放在顶点里而不是材质里：所有图标共用一个材质，Canvas 仍然可以把它们合成一个批次；
    /// 改参数只会让这一个图形重建网格（几个顶点），不会产生新的材质实例。
    /// </summary>
    [RequireComponent(typeof(Graphic))]
    [DisallowMultipleComponent]
    public sealed class UIEffectCoords : BaseMeshEffect
    {
        [SerializeField] private Vector2 parameters = new Vector2(1f, 0f);

        public Vector2 Parameters
        {
            get => parameters;
            set
            {
                if (parameters == value) return;
                parameters = value;
                if (graphic != null) graphic.SetVerticesDirty();
            }
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            EnableTexCoord1();
        }

        /// <summary>Canvas 默认只传 UV0，要让 Shader 读到 UV1 必须打开这个通道。</summary>
        private void EnableTexCoord1()
        {
            var canvas = graphic != null ? graphic.canvas : null;
            if (canvas != null) canvas.additionalShaderChannels |= AdditionalCanvasShaderChannels.TexCoord1;
        }

        protected override void OnCanvasHierarchyChanged()
        {
            base.OnCanvasHierarchyChanged();
            EnableTexCoord1();
        }

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive() || vh.currentVertCount == 0) return;

            var v = new UIVertex();
            Vector2 min = new Vector2(float.MaxValue, float.MaxValue), max = new Vector2(float.MinValue, float.MinValue);
            for (int i = 0; i < vh.currentVertCount; i++)
            {
                vh.PopulateUIVertex(ref v, i);
                min = Vector2.Min(min, v.position);
                max = Vector2.Max(max, v.position);
            }

            Vector2 size = max - min;
            if (size.x <= 0f) size.x = 1f;
            if (size.y <= 0f) size.y = 1f;

            for (int i = 0; i < vh.currentVertCount; i++)
            {
                vh.PopulateUIVertex(ref v, i);
                v.uv1 = new Vector4((v.position.x - min.x) / size.x, (v.position.y - min.y) / size.y, parameters.x, parameters.y);
                vh.SetUIVertex(v, i);
            }
        }
    }
}
