#if UNITY_EDITOR
using System.Collections;
using System.IO;
using UnityEngine;

namespace Constellation
{
    /// <summary>
    /// 에디터 전용. 가짜 손을 대본대로 움직여 체험을 처음부터 끝까지 돌리면서 단계마다 Game 뷰를 PNG로 저장한다.
    /// 메뉴 Constellation > 스크린샷 찍기로 시작한다. 빌드에는 들어가지 않는다.
    /// 저장 위치: 프로젝트 폴더의 Screenshots/ (해상도는 Game 뷰 크기를 따른다)
    /// </summary>
    public class ScreenshotDirector : MonoBehaviour
    {
        public const string RequestKey = "Constellation.ScreenshotRequested";
        public const string QuitKey = "Constellation.ScreenshotQuit";
        public const string OutputFolder = "Screenshots";

        /// <summary>메뉴에서 촬영을 요청했는지. 플레이 모드에 들어온 뒤 한 번 읽고 지운다.</summary>
        public static bool Requested
        {
            get { return UnityEditor.SessionState.GetBool(RequestKey, false); }
        }

        /// <summary>촬영 중이면 true. 이때 카드 업로드와 진짜 별자리 기록은 서버에 쓰지 않고 성공한 것처럼 꾸민다.</summary>
        public static bool Active { get; private set; }

        void OnDestroy()
        {
            Active = false;
        }

        // 이을 별(줄 × 칸 배치 기준). 지그재그로 올라가는 모양이 되게 골랐다.
        static readonly int[] k_StarPath = { 3, 14, 5, 16, 7, 26 };

        ConstellationConfig m_Config;
        SessionController m_Session;
        HandInput m_Hands;
        KeywordSelector m_Keywords;
        StarField m_Stars;
        Transform m_Head;
        HandInput.SimScript m_Script;

        public void Init(ConstellationConfig config, SessionController session, HandInput hands, KeywordSelector keywords, StarField stars, Transform head)
        {
            m_Config = config;
            m_Session = session;
            m_Hands = hands;
            m_Keywords = keywords;
            m_Stars = stars;
            m_Head = head;

            UnityEditor.SessionState.SetBool(RequestKey, false);
            Active = true;
            m_Script = new HandInput.SimScript();
            m_Hands.Script = m_Script;
            Directory.CreateDirectory(OutputFolder);
            StartCoroutine(Run());
        }

        IEnumerator Run()
        {
            Debug.Log("[Constellation] 스크린샷 촬영을 시작합니다. 끝날 때까지 Game 뷰를 그대로 두세요.");

            // 1. 대기 화면
            m_Script.pitch = 8f;
            yield return new WaitForSeconds(4f); // 은하수와 소리가 준비되기를 기다린다.
            yield return Shot("01_idle");

            // 2. 손을 들어 키워드 선택으로
            m_Script.handVisible = true;
            m_Script.point = InFront(0.4f, -0.1f);
            // 모드 고르기가 있으면 '나만의 별자리'(첫 번째)를 고른다.
            float waited = 0f;
            while (m_Session.State != SessionState.KeywordSelect && m_Session.State != SessionState.ModeSelect && waited < 5f)
            {
                waited += Time.deltaTime;
                yield return null;
            }
            if (m_Session.State == SessionState.ModeSelect && m_Session.choiceSelector != null)
            {
                yield return new WaitForSeconds(1.2f);
                // 아이콘과 설명이 다 보이게 조금 내려다보고, 손은 옆에서 다가가 글자를 가리지 않게 한다.
                m_Script.pitch = k_ChoicePitch;
                yield return HoverFromSide(m_Session.choiceSelector.GetOrbPosition(0));
                yield return Shot("02a_mode");
                yield return PinchAt(m_Session.choiceSelector.GetOrbPosition(0));
            }
            yield return WaitForState(SessionState.KeywordSelect, 5f);
            yield return new WaitForSeconds(1.2f);
            m_Script.pitch = k_ChoicePitch;
            yield return HoverFromSide(m_Keywords.GetOrbPosition(0));
            yield return Shot("02_keyword");

            // 3. 키워드 하나를 집는다 → 별이 나타난다.
            yield return PinchAt(m_Keywords.GetOrbPosition(0));
            yield return WaitForState(SessionState.Drawing, 5f);
            m_Script.pitch = 20f;
            m_Script.point = InFront(0.35f, -0.12f);
            yield return new WaitForSeconds(1.6f);
            yield return Shot("03_stars");

            // 4. 별을 차례로 잇는다.
            int picked = 0;
            for (int i = 0; i < k_StarPath.Length; i++)
            {
                int star = k_StarPath[i];
                if (star >= m_Stars.Count)
                    continue;
                Vector3 target = m_Stars.GetWorldPosition(star);
                // 별 근처로 다가가 힌트(커지는 별, 고리)가 보이게 한다.
                m_Script.point = target + (m_Head.position - target).normalized * 0.03f + Vector3.down * 0.03f;
                yield return new WaitForSeconds(0.35f);
                if (picked == 2)
                    yield return Shot("04_hover");
                int before = m_Session.drawer.Count;
                yield return PinchAt(target);
                picked++;
                // 한 번 집으면 별은 하나만 이어져야 한다(가까운 별이 함께 이어지던 문제).
                Check("한 번 집기 = 별 하나", m_Session.drawer.Count == before + 1, before + "→" + m_Session.drawer.Count);
                if (picked == 2)
                {
                    // 별 두 개를 처음 이으면 오른손 주먹(지우기) 시범이 잠깐 나온다.
                    yield return new WaitForSeconds(0.8f);
                    yield return Shot("05a_undo_demo");
                }
                if (picked == 3)
                {
                    // 세 개째에는 왼손 주먹(돌아가기) 시범이 지우기 시범에 이어 잠깐 나온다.
                    yield return new WaitForSeconds(2.5f);
                    yield return Shot("05b_back_demo");
                }
                if (picked == 4)
                {
                    yield return new WaitForSeconds(0.1f);
                    yield return Shot("05_drawing");

                    // 오른손 주먹을 잠깐 쥐었다 펴면 마지막 별이 지워진다. 확인한 뒤 같은 별을 다시 잇는다.
                    int count = m_Session.drawer.Count;
                    m_Script.rightFist = true;
                    yield return new WaitForSeconds(0.5f);
                    m_Script.rightFist = false;
                    yield return new WaitForSeconds(0.4f);
                    Check("오른손 주먹 짧게 = 마지막 별 지우기", m_Session.drawer.Count == count - 1, count + "→" + m_Session.drawer.Count);
                    yield return PinchAt(target);
                }
            }
            yield return new WaitForSeconds(0.5f);

            // 5. 양손을 떨어뜨렸다가 모아 완성한다.
            m_Script.point = InFront(m_Config.ActiveStarZone.distance * 0.8f, -0.05f);
            m_Script.bothMode = 1;
            yield return new WaitForSeconds(0.4f);
            m_Script.bothMode = 2;
            yield return WaitForState(SessionState.AiRequest, 4f);
            m_Script.bothMode = 0;
            m_Script.handVisible = false;
            yield return new WaitForSeconds(0.45f);
            yield return Shot("06_complete");

            // 6. 결과 화면(이야기가 다 나온 뒤), 그리고 고르기 버튼이 뜬 뒤
            yield return WaitForState(SessionState.Result, m_Config.aiTimeoutSeconds + 6f);
            m_Script.pitch = 0f;
            yield return new WaitForSeconds(6f);
            yield return Shot("07_result");
            float until = Time.unscaledTime + 60f;
            while (m_Session.State == SessionState.Result && !m_Session.confirmButton.IsVisible && Time.unscaledTime < until)
                yield return null;
            if (m_Session.State == SessionState.Result)
            {
                m_Script.pitch = -14f;
                yield return new WaitForSeconds(1.5f);
                yield return Shot("07b_choice");
                yield return PinchAt(m_Session.confirmButton.Position);
            }

            // 7. 하늘에 올리기와 마지막 화면('내 별자리 찾기' 주소). 촬영 중에는 서버에 올리지 않고 성공한 것처럼 보여 준다.
            yield return WaitForState(SessionState.Card, m_Config.choiceTimeoutSeconds + 2f);
            if (m_Session.State == SessionState.Card)
            {
                m_Script.pitch = 10f;
                yield return new WaitForSeconds(2.5f);
                if (m_Session.State == SessionState.Card)
                    yield return Shot("08_card");
                until = Time.unscaledTime + m_Config.ascendWaitMaxSeconds + m_Config.ascendSeconds + 6f;
                while (m_Session.State == SessionState.Card && !m_Session.FinalShown && Time.unscaledTime < until)
                    yield return null;
                if (m_Session.FinalShown)
                {
                    yield return new WaitForSeconds(1.5f);
                    yield return Shot("09_final");
                }
            }

            // 8. 진짜 별자리 한 바퀴: 대기 화면으로 돌아오면 다시 손을 들어 '진짜 별자리'를 고른다.
            if (m_Session.choiceSelector != null && m_Config.enableRealMode)
                yield return RunRealMode();

            Debug.Log("[Constellation] 스크린샷 촬영 끝. 폴더: " + Path.GetFullPath(OutputFolder));
            m_Hands.Script = null;
            yield return new WaitForSeconds(0.5f);

            if (UnityEditor.SessionState.GetBool(QuitKey, false))
                UnityEditor.EditorApplication.Exit(0);
            else
                UnityEditor.EditorApplication.isPlaying = false;
        }

        IEnumerator RunRealMode()
        {
            // 손을 내리지 않고 든 채로 다시 시작한다. 인사가 끝나면 곧바로 다음 체험이 시작되어야 한다
            // (예전에는 손을 한 번 내렸다 들거나 10초를 더 기다려야 했다).
            m_Script.handVisible = true;
            m_Script.pitch = 8f;
            m_Script.point = InFront(0.4f, -0.1f);
            yield return WaitForState(SessionState.Idle, m_Config.cardSeconds + 6f);
            if (m_Session.State != SessionState.Idle)
                yield break;
            float idleAt = Time.unscaledTime;
            yield return WaitForState(SessionState.ModeSelect, m_Config.endCooldownSeconds + 6f);
            float waited = Time.unscaledTime - idleAt;
            Check("손을 든 채로 다시 시작", m_Session.State == SessionState.ModeSelect && waited <= m_Config.endCooldownSeconds + 2f, waited.ToString("0.0") + "초");
            if (m_Session.State != SessionState.ModeSelect)
                yield break;
            yield return new WaitForSeconds(1.2f);
            yield return PinchAt(m_Session.choiceSelector.GetOrbPosition(1));

            // 오늘 밤 별자리 고르기
            yield return WaitForState(SessionState.RealSelect, 5f);
            yield return new WaitForSeconds(1.2f);
            m_Script.pitch = k_ChoicePitch;
            yield return HoverFromSide(m_Session.choiceSelector.GetOrbPosition(0));
            yield return Shot("10_real_select");
            yield return PinchAt(m_Session.choiceSelector.GetOrbPosition(0));

            // 깜빡이는 별을 차례로 집어 잇는다.
            yield return WaitForState(SessionState.RealTrace, 6f);
            m_Script.pitch = 20f;
            yield return new WaitForSeconds(1.2f);
            // 두 개를 이은 뒤 왼손 주먹을 쥐고 있으면 별자리 고르기로 돌아간다. 확인한 뒤 다시 골라 처음부터 잇는다.
            for (int k = 0; k < 2 && m_Session.State == SessionState.RealTrace; k++)
            {
                int next = m_Stars.PreferredIndex;
                if (next >= 0 && next < m_Stars.Count)
                    yield return PinchAt(m_Stars.GetWorldPosition(next));
            }
            m_Script.leftFist = true;
            yield return new WaitForSeconds(0.6f);
            yield return Shot("11a_fist_back");
            yield return new WaitForSeconds(m_Config.backHoldSeconds);
            Check("왼손 주먹 쥐고 있기 = 돌아가기", m_Session.State == SessionState.RealSelect, m_Session.State.ToString());
            m_Script.leftFist = false;
            if (m_Session.State == SessionState.RealSelect)
            {
                yield return new WaitForSeconds(1.2f);
                yield return PinchAt(m_Session.choiceSelector.GetOrbPosition(0));
                yield return WaitForState(SessionState.RealTrace, 6f);
                yield return new WaitForSeconds(1.2f);
            }

            float until = Time.unscaledTime + 40f;
            int traced = 0;
            while (m_Session.State == SessionState.RealTrace && Time.unscaledTime < until)
            {
                int next = m_Stars.PreferredIndex;
                if (next < 0 || next >= m_Stars.Count)
                {
                    yield return null;
                    continue;
                }
                yield return PinchAt(m_Stars.GetWorldPosition(next));
                traced++;
                if (traced == 2)
                    yield return Shot("11_real_trace");
            }

            // 옛이야기와 마지막 화면(찾기 주소)
            m_Script.handVisible = false;
            yield return WaitForState(SessionState.RealStory, 20f);
            m_Script.pitch = 4f;
            yield return new WaitForSeconds(5f);
            yield return Shot("12_real_story");
            yield return WaitForState(SessionState.RealEnd, 60f);
            if (m_Session.State == SessionState.RealEnd)
            {
                m_Script.pitch = -10f;
                yield return new WaitForSeconds(2.5f);
                yield return Shot("13_real_end");
            }
        }

        // 촬영하면서 동작을 함께 확인한다. 결과는 콘솔에 '[검증]'으로 남는다.
        static void Check(string what, bool ok, string detail)
        {
            if (ok)
                Debug.Log("[Constellation][검증] 통과: " + what + " (" + detail + ")");
            else
                Debug.LogWarning("[Constellation][검증] 실패: " + what + " (" + detail + ")");
        }

        // 아이콘을 고르는 화면을 찍을 때의 고개 각도. 아이콘이 시선 아래에 있어 내려다보지 않으면 화면 아래로 잘린다.
        const float k_ChoicePitch = -18f;

        // 손을 아이콘 오른쪽 아래에서 다가가게 해, 손이 아이콘 아래의 설명 글자를 가리지 않게 한다.
        IEnumerator HoverFromSide(Vector3 orb)
        {
            Vector3 right = m_Head.right;
            right.y = 0f;
            right = right.sqrMagnitude > 0.0001f ? right.normalized : Vector3.right;
            m_Script.point = orb + right * 0.05f + Vector3.up * 0.015f + (m_Head.position - orb).normalized * 0.03f;
            yield return new WaitForSeconds(0.8f);
        }

        // 머리 앞(시선 방향이 아니라 수평 정면) 기준의 한 점
        Vector3 InFront(float distance, float height)
        {
            Vector3 forward = m_Head.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.0001f)
                forward = Vector3.forward;
            return m_Head.position + forward.normalized * distance + Vector3.up * height;
        }

        IEnumerator PinchAt(Vector3 position)
        {
            m_Script.point = position;
            m_Script.pinch = false;
            yield return new WaitForSeconds(0.15f);
            m_Script.pinch = true;
            yield return new WaitForSeconds(0.25f);
            m_Script.pinch = false;
            yield return new WaitForSeconds(0.2f);
        }

        IEnumerator WaitForState(SessionState state, float timeout)
        {
            float until = Time.unscaledTime + timeout;
            while (m_Session.State != state && Time.unscaledTime < until)
                yield return null;
            if (m_Session.State != state)
                Debug.LogWarning("[Constellation] 스크린샷: " + state + " 상태에 도달하지 못했습니다(현재 " + m_Session.State + "). 계속 진행합니다.");
        }

        IEnumerator Shot(string shotName)
        {
            yield return new WaitForEndOfFrame();
            string path = Path.Combine(OutputFolder, shotName + ".png");
            ScreenCapture.CaptureScreenshot(path);
            Debug.Log("[Constellation] 저장: " + path);
            // 파일이 쓰일 때까지 두 프레임 기다린다.
            yield return null;
            yield return null;
        }
    }
}
#endif
