using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;

namespace Constellation
{
    /// <summary>
    /// 실제 밤하늘 위의 진짜 별자리 선(은빛).
    ///  - 은빛 도감: 누군가 한 번이라도 찾은 별자리는 대기 화면 하늘에 은은한 은빛 선으로 남는다(서버 /real/found).
    ///  - 강조: 방금 따라 이은 별자리를 실제 자리에서 밝게 보여 주고 이름표를 붙인다.
    /// 체험자들의 별자리(모두의 하늘, 금빛)와 헷갈리지 않게 은빛으로 가늘게 그린다.
    /// </summary>
    public class RealFigures : MonoBehaviour
    {
        [Serializable]
        class FoundResponse
        {
            public string[] ids;
        }

        const float k_Radius = 78f; // 배경 별(80m)보다 조금 안쪽
        const float k_FetchTimeout = 6f;

        ConstellationConfig m_Config;
        Transform m_Head;
        RealSky m_Sky;
        Mesh m_FoundMesh;
        Material m_FoundMaterial;
        MeshRenderer m_FoundRenderer;
        Mesh m_HighlightMesh;
        Material m_HighlightMaterial;
        MeshRenderer m_HighlightRenderer;
        TextMeshPro m_Label;
        readonly HashSet<string> m_Found = new HashSet<string>();
        float m_Highlight;
        float m_HighlightTarget;
        float m_FoundLevel = 1f;
        Coroutine m_Fetch;

        public void Init(ConstellationConfig config, Transform head)
        {
            m_Config = config;
            m_Head = head;
            m_Sky = RealSky.Get(config);

            m_FoundMesh = new Mesh();
            m_FoundMesh.name = "Real Figures (found)";
            m_FoundMaterial = VisualFactory.CreateMaterial("Line");
            m_FoundMaterial.SetColor(VisualFactory.ColorId, config.realFigureColor);
            m_FoundRenderer = VisualFactory.CreateQuadRenderer("Found Figures", transform, m_FoundMaterial);
            m_FoundRenderer.GetComponent<MeshFilter>().sharedMesh = m_FoundMesh;
            m_FoundRenderer.enabled = false;

            m_HighlightMesh = new Mesh();
            m_HighlightMesh.name = "Real Figure (highlight)";
            m_HighlightMaterial = VisualFactory.CreateMaterial("Line");
            m_HighlightMaterial.SetColor(VisualFactory.ColorId, config.realFigureColor);
            m_HighlightRenderer = VisualFactory.CreateQuadRenderer("Highlight Figure", transform, m_HighlightMaterial);
            m_HighlightRenderer.GetComponent<MeshFilter>().sharedMesh = m_HighlightMesh;
            m_HighlightRenderer.enabled = false;

            float size = k_Radius * 0.026f;
            m_Label = TextFactory.Create("Real Figure Label", transform, size, new Vector2(size * 16f, size * 2.2f), TextAlignmentOptions.Center, config.textColor);
            m_Label.textWrappingMode = TextWrappingModes.NoWrap;
            m_Label.gameObject.SetActive(false);
        }

        /// <summary>서버에서 찾은 별자리 목록을 받아 은빛 도감을 다시 그린다. 대기 화면으로 돌아올 때 부른다.</summary>
        public void Refresh()
        {
            if (m_Sky == null || !m_Config.enableRealMode || !m_Config.showFoundFigures)
                return;
            AppSecrets secrets = AppSecrets.Load();
            if (!secrets.IsConfigured)
                return;
            if (m_Fetch != null)
                StopCoroutine(m_Fetch);
            m_Fetch = StartCoroutine(Fetch(secrets));
        }

        /// <summary>방금 찾은 별자리를 도감에 더한다(서버 목록을 기다리지 않고).</summary>
        public void MarkFound(string id)
        {
            if (m_Sky == null || string.IsNullOrEmpty(id) || !m_Found.Add(id))
                return;
            RebuildFound();
        }

        /// <summary>이 별자리를 실제 자리에서 밝게 보여 주고 이름표를 붙인다. null이면 끈다.</summary>
        public void Highlight(RealConstellation constellation)
        {
            if (m_Sky == null)
                return;
            if (constellation == null)
            {
                m_HighlightTarget = 0f;
                return;
            }
            List<Vector3> vertices = new List<Vector3>();
            List<Vector2> uv = new List<Vector2>();
            List<Color> colors = new List<Color>();
            List<int> triangles = new List<int>();
            AddFigure(constellation, vertices, uv, colors, triangles, 0.0016f);
            Fill(m_HighlightMesh, vertices, uv, colors, triangles);

            Vector3 center = m_Sky.CenterDirection(constellation);
            Vector3 right = Vector3.Cross(Vector3.up, center).normalized;
            Vector3 up = Vector3.Cross(center, right);
            Vector3 below = (center - up * 0.16f).normalized * k_Radius;
            m_Label.transform.localPosition = below;
            m_Label.transform.localRotation = Quaternion.LookRotation(below.normalized, up);
            m_Label.text = constellation.DisplayName;
            m_HighlightTarget = 1f;
        }

        /// <summary>도감 선의 밝기(0~1). 별을 잇는 동안에는 낮춘다.</summary>
        public void SetFoundLevel(float level)
        {
            m_FoundLevel = Mathf.Clamp01(level);
        }

        /// <summary>이 별자리의 실제 자리(월드, 따라 잇기 별 순서). 날려 보낼 곳.</summary>
        public void GetWorldPoints(RealConstellation constellation, Vector3 headPosition, List<Vector3> result)
        {
            result.Clear();
            if (m_Sky == null || constellation == null)
                return;
            for (int i = 0; i < constellation.StarCount; i++)
                result.Add(headPosition + m_Sky.Direction(constellation.Ra(i), constellation.Dec(i)) * k_Radius);
        }

        IEnumerator Fetch(AppSecrets secrets)
        {
            using (UnityWebRequest request = UnityWebRequest.Get(secrets.Url("/real/found")))
            {
                request.timeout = Mathf.CeilToInt(k_FetchTimeout);
                yield return request.SendWebRequest();
                if (request.result == UnityWebRequest.Result.Success && request.responseCode == 200)
                {
                    FoundResponse response = null;
                    try
                    {
                        response = JsonUtility.FromJson<FoundResponse>(request.downloadHandler.text);
                    }
                    catch (Exception)
                    {
                        response = null;
                    }
                    if (response != null && response.ids != null)
                    {
                        for (int i = 0; i < response.ids.Length; i++)
                        {
                            if (!string.IsNullOrEmpty(response.ids[i]))
                                m_Found.Add(response.ids[i]);
                        }
                    }
                }
                else if (m_Config.logStateChanges)
                {
                    Debug.Log("[Constellation] 찾은 별자리 목록을 받지 못했습니다: " + request.responseCode + " " + request.result);
                }
            }
            m_Fetch = null;
            RebuildFound();
        }

        void RebuildFound()
        {
            List<Vector3> vertices = new List<Vector3>();
            List<Vector2> uv = new List<Vector2>();
            List<Color> colors = new List<Color>();
            List<int> triangles = new List<int>();
            foreach (string id in m_Found)
            {
                RealConstellation constellation = m_Sky.Find(id);
                if (constellation != null)
                    AddFigure(constellation, vertices, uv, colors, triangles, 0.0009f);
            }
            Fill(m_FoundMesh, vertices, uv, colors, triangles);
            m_FoundRenderer.enabled = vertices.Count > 0;
        }

        // 전체 별자리 선을 지평선 위만 그린다.
        void AddFigure(RealConstellation constellation, List<Vector3> vertices, List<Vector2> uv, List<Color> colors, List<int> triangles, float halfWidth)
        {
            float[] figure = constellation.figure;
            if (figure == null)
                return;
            float width = k_Radius * halfWidth;
            for (int i = 0; i + 3 < figure.Length; i += 4)
            {
                Vector3 a = m_Sky.Direction(figure[i], figure[i + 1]);
                Vector3 b = m_Sky.Direction(figure[i + 2], figure[i + 3]);
                if (a.y < 0.02f || b.y < 0.02f)
                    continue;
                a *= k_Radius;
                b *= k_Radius;
                // 선 끝을 별에서 조금 떼어 별빛을 가리지 않게 한다.
                Vector3 along = (b - a).normalized;
                float gap = k_Radius * 0.006f;
                a += along * gap;
                b -= along * gap;
                Vector3 side = Vector3.Cross(along, -a.normalized).normalized * width;
                int first = vertices.Count;
                vertices.Add(a - side);
                vertices.Add(a + side);
                vertices.Add(b - side);
                vertices.Add(b + side);
                uv.Add(new Vector2(0f, 0f));
                uv.Add(new Vector2(0f, 1f));
                uv.Add(new Vector2(1f, 0f));
                uv.Add(new Vector2(1f, 1f));
                for (int k = 0; k < 4; k++)
                    colors.Add(Color.white);
                triangles.Add(first);
                triangles.Add(first + 1);
                triangles.Add(first + 2);
                triangles.Add(first + 2);
                triangles.Add(first + 1);
                triangles.Add(first + 3);
            }
        }

        static void Fill(Mesh mesh, List<Vector3> vertices, List<Vector2> uv, List<Color> colors, List<int> triangles)
        {
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
        }

        void LateUpdate()
        {
            if (m_Config == null || m_Head == null)
                return;
            transform.position = m_Head.position;

            float dt = Time.deltaTime;
            m_Highlight = Mathf.MoveTowards(m_Highlight, m_HighlightTarget, dt / 1.2f);
            m_HighlightRenderer.enabled = m_Highlight > 0.01f;
            m_Label.gameObject.SetActive(m_Highlight > 0.01f);
            if (m_Highlight > 0.01f)
            {
                float pulse = 0.85f + 0.15f * Mathf.Sin(Time.time * 2f);
                m_HighlightMaterial.SetFloat(VisualFactory.IntensityId, 1.4f * m_Highlight * pulse);
                m_Label.alpha = m_Highlight;
            }
            m_FoundMaterial.SetFloat(VisualFactory.IntensityId, m_Config.foundFigureBrightness * m_FoundLevel);
        }

        void OnDestroy()
        {
            VisualFactory.DestroyObject(m_FoundMesh);
            VisualFactory.DestroyObject(m_FoundMaterial);
            VisualFactory.DestroyObject(m_HighlightMesh);
            VisualFactory.DestroyObject(m_HighlightMaterial);
        }
    }
}
