using System;
using System.Collections.Generic;
using UnityEngine;

namespace Constellation
{
    /// <summary>진짜 별자리 하나(Resources/Data/real_constellations.json, tools/build_real_sky.py가 만든다).</summary>
    [Serializable]
    public class RealConstellation
    {
        public string id;
        public string name;
        public string sub;
        public string en;
        public string season;
        public string story;
        /// <summary>따라 잇기에 쓰는 별: [적경, 적위, 등급] × N (도)</summary>
        public float[] stars;
        /// <summary>stars 안의 번호 두 개씩 = 선분</summary>
        public int[] lines;
        /// <summary>따라 잇는 순서(stars 안의 번호). 이미 이은 별로 되돌아가는 걸음도 들어 있다.</summary>
        public int[] trace;
        /// <summary>전체 별자리 선: [적경1, 적위1, 적경2, 적위2] × 선분 수</summary>
        public float[] figure;

        public int StarCount { get { return stars != null ? stars.Length / 3 : 0; } }
        public float Ra(int index) { return stars[index * 3]; }
        public float Dec(int index) { return stars[index * 3 + 1]; }
        public float Magnitude(int index) { return stars[index * 3 + 2]; }

        /// <summary>이름표에 쓰는 이름. 다른 이름이 있으면 함께 적는다(예: 오리온자리 · 삼태성).</summary>
        public string DisplayName
        {
            get { return string.IsNullOrEmpty(sub) ? name : name + " · " + sub; }
        }
    }

    /// <summary>
    /// 실제 밤하늘. 오늘 날짜 저녁(config.realSkyHour시) 서울 하늘에서 별과 별자리가 어디에 있는지 계산한다.
    /// 별 목록과 별자리 선은 d3-celestial(BSD-3-Clause, (c) 2015 Olaf Frohn)에서 tools/build_real_sky.py로 추렸다.
    ///
    /// 방향은 체험 공간 기준이다. config.realSkyForwardAzimuth(기본 90 = 동쪽, 은하수가 정면에서 떠오른다)가 월드 +Z(정면)에 온다.
    /// 강의실의 실제 방위와는 맞추지 않는다(헤드셋이 어느 쪽을 보고 켜질지 모르기 때문이다).
    /// 별자리가 하늘을 도는 움직임은 넣지 않는다. 앱을 켤 때 한 번 계산한 하늘을 쓴다.
    /// </summary>
    public class RealSky
    {
        [Serializable]
        class StarFile
        {
            public float[] stars;
        }

        [Serializable]
        class ConstellationFile
        {
            public RealConstellation[] items;
        }

        static RealSky s_Instance;

        readonly float[] m_Stars;              // [적경, 적위, 등급, 색지수] × N
        readonly RealConstellation[] m_Constellations;
        readonly double m_LocalSiderealDegrees;
        readonly float m_Latitude;
        readonly float m_ForwardAzimuth;

        public DateTime SkyTimeUtc { get; private set; }
        public int StarCount { get { return m_Stars != null ? m_Stars.Length / 4 : 0; } }
        public IList<RealConstellation> Constellations { get { return m_Constellations; } }

        /// <summary>데이터를 읽어 오늘 저녁 하늘을 계산한다. 데이터가 없으면 null(무작위 별을 쓴다).</summary>
        public static RealSky Get(ConstellationConfig config)
        {
            if (s_Instance != null || config == null || !config.enableRealSky)
                return s_Instance;
            try
            {
                TextAsset starText = Resources.Load<TextAsset>("Data/real_stars");
                TextAsset constellationText = Resources.Load<TextAsset>("Data/real_constellations");
                if (starText == null || constellationText == null)
                {
                    Debug.LogWarning("[Constellation] 실제 밤하늘 데이터가 없어 무작위 별을 씁니다(Resources/Data/real_stars.json).");
                    return null;
                }
                StarFile stars = JsonUtility.FromJson<StarFile>(starText.text);
                ConstellationFile constellations = JsonUtility.FromJson<ConstellationFile>(constellationText.text);
                s_Instance = new RealSky(config, stars.stars, constellations.items ?? new RealConstellation[0]);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Constellation] 실제 밤하늘 데이터를 읽지 못했습니다: " + e.Message);
                s_Instance = null;
            }
            return s_Instance;
        }

        RealSky(ConstellationConfig config, float[] stars, RealConstellation[] constellations)
        {
            m_Stars = stars ?? new float[0];
            m_Constellations = constellations;
            m_Latitude = config.realSkyLatitude;
            m_ForwardAzimuth = config.realSkyForwardAzimuth;

            // 오늘(한국 날짜) 저녁 realSkyHour시를 세계시로 바꾼다.
            DateTime nowKorea = DateTime.UtcNow.AddHours(9);
            DateTime evening = new DateTime(nowKorea.Year, nowKorea.Month, nowKorea.Day, 0, 0, 0, DateTimeKind.Utc)
                .AddHours(Mathf.Clamp(config.realSkyHour, 0f, 23.99f)).AddHours(-9);
            SkyTimeUtc = evening;
            m_LocalSiderealDegrees = LocalSidereal(evening, config.realSkyLongitude);
        }

        /// <summary>그리니치 평균 항성시 + 경도(도).</summary>
        static double LocalSidereal(DateTime utc, double longitude)
        {
            double julian = utc.Subtract(new DateTime(2000, 1, 1, 12, 0, 0, DateTimeKind.Utc)).TotalDays;
            double gmst = 280.46061837 + 360.98564736629 * julian;
            double lst = (gmst + longitude) % 360.0;
            return lst < 0 ? lst + 360.0 : lst;
        }

        /// <summary>적경·적위(도)를 고도·방위(도, 방위는 북쪽 0에서 동쪽으로)로 바꾼다.</summary>
        public void ToHorizontal(float raDegrees, float decDegrees, out float altitude, out float azimuth)
        {
            double hourAngle = (m_LocalSiderealDegrees - raDegrees) * Mathf.Deg2Rad;
            double dec = decDegrees * Mathf.Deg2Rad;
            double lat = m_Latitude * Mathf.Deg2Rad;
            double sinAlt = Math.Sin(dec) * Math.Sin(lat) + Math.Cos(dec) * Math.Cos(lat) * Math.Cos(hourAngle);
            double alt = Math.Asin(Math.Max(-1.0, Math.Min(1.0, sinAlt)));
            double az = Math.Atan2(-Math.Cos(dec) * Math.Sin(hourAngle), Math.Sin(dec) * Math.Cos(lat) - Math.Cos(dec) * Math.Cos(hourAngle) * Math.Sin(lat));
            altitude = (float)(alt * Mathf.Rad2Deg);
            float azDeg = (float)(az * Mathf.Rad2Deg);
            azimuth = azDeg < 0f ? azDeg + 360f : azDeg;
        }

        /// <summary>적경·적위를 체험 공간의 방향(단위 벡터, 머리 기준)으로 바꾼다.</summary>
        public Vector3 Direction(float raDegrees, float decDegrees)
        {
            float altitude, azimuth;
            ToHorizontal(raDegrees, decDegrees, out altitude, out azimuth);
            return DirectionFromHorizontal(altitude, azimuth);
        }

        /// <summary>
        /// 고도·방위를 방향으로. 정면(+Z)이 realSkyForwardAzimuth, 오른쪽(+X)은 정면에서 시계 방향(남쪽을 보면 서쪽).
        /// </summary>
        public Vector3 DirectionFromHorizontal(float altitude, float azimuth)
        {
            float relative = (azimuth - m_ForwardAzimuth) * Mathf.Deg2Rad;
            float alt = altitude * Mathf.Deg2Rad;
            float c = Mathf.Cos(alt);
            return new Vector3(Mathf.Sin(relative) * c, Mathf.Sin(alt), Mathf.Cos(relative) * c);
        }

        /// <summary>별 하나: 방향, 등급, 색지수.</summary>
        public void GetStar(int index, out Vector3 direction, out float magnitude, out float colorIndex)
        {
            int i = index * 4;
            direction = Direction(m_Stars[i], m_Stars[i + 1]);
            magnitude = m_Stars[i + 2];
            colorIndex = m_Stars[i + 3];
        }

        /// <summary>별자리의 가운데(따라 잇기 별들의 평균 방향).</summary>
        public Vector3 CenterDirection(RealConstellation constellation)
        {
            Vector3 sum = Vector3.zero;
            for (int i = 0; i < constellation.StarCount; i++)
                sum += Direction(constellation.Ra(i), constellation.Dec(i));
            return sum.sqrMagnitude > 0.0001f ? sum.normalized : Vector3.up;
        }

        /// <summary>별자리 가운데의 고도(도).</summary>
        public float CenterAltitude(RealConstellation constellation)
        {
            return Mathf.Asin(Mathf.Clamp(CenterDirection(constellation).y, -1f, 1f)) * Mathf.Rad2Deg;
        }

        /// <summary>별자리 가운데의 방위를 "남동쪽"처럼 말로.</summary>
        public string CompassWord(RealConstellation constellation)
        {
            Vector3 center = Vector3.zero;
            for (int i = 0; i < constellation.StarCount; i++)
            {
                float alt, az;
                ToHorizontal(constellation.Ra(i), constellation.Dec(i), out alt, out az);
                float r = az * Mathf.Deg2Rad;
                center += new Vector3(Mathf.Sin(r), 0f, Mathf.Cos(r));
            }
            float azimuth = Mathf.Atan2(center.x, center.z) * Mathf.Rad2Deg;
            if (azimuth < 0f)
                azimuth += 360f;
            string[] words = { "북쪽", "북동쪽", "동쪽", "남동쪽", "남쪽", "남서쪽", "서쪽", "북서쪽" };
            return words[Mathf.RoundToInt(azimuth / 45f) % 8];
        }

        /// <summary>오늘 저녁 이 고도(도) 위에 떠 있는 별자리들.</summary>
        public List<RealConstellation> Visible(float minAltitude)
        {
            List<RealConstellation> result = new List<RealConstellation>();
            for (int i = 0; i < m_Constellations.Length; i++)
            {
                if (CenterAltitude(m_Constellations[i]) >= minAltitude)
                    result.Add(m_Constellations[i]);
            }
            return result;
        }

        public RealConstellation Find(string id)
        {
            for (int i = 0; i < m_Constellations.Length; i++)
            {
                if (m_Constellations[i].id == id)
                    return m_Constellations[i];
            }
            return null;
        }

        /// <summary>은하수 띠가 놓이는 큰 원의 축(은하 북극 방향)과 은하 중심 방향.</summary>
        public void GalacticFrame(out Vector3 pole, out Vector3 center)
        {
            // 은하 북극: 적경 192.859도, 적위 27.128도. 은하 중심: 적경 266.405도, 적위 -28.936도.
            pole = Direction(192.859f, 27.128f);
            center = Direction(266.405f, -28.936f);
        }
    }
}
