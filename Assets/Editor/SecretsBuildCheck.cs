using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Constellation.EditorTools
{
    /// <summary>
    /// 기기(Android) 빌드 전에 Resources/constellation_secrets.json 이 있는지 확인한다.
    /// 이 파일 없이 빌드하면 앱이 서버를 부르지 않아 낭독(TTS), AI 이야기, 카드 업로드가 모두 조용히 빠지고,
    /// '나만의 별자리' 마지막 화면에 찾기 주소 대신 '이 하늘에만 남았어요'가 뜬다. 실기기에서 늦게 알게 되므로 빌드를 멈춘다.
    /// 서버 없이 일부러 빌드하려면 Constellation > 서버 없이 빌드 허용 을 켠다.
    /// 파일 내용(주소, 토큰)은 읽어서 형식만 확인하고 어디에도 출력하지 않는다.
    /// </summary>
    public class SecretsBuildCheck : IPreprocessBuildWithReport
    {
        const string k_AllowKey = "Constellation.AllowBuildWithoutSecrets";
        const string k_MenuPath = "Constellation/서버 없이 빌드 허용";

        public int callbackOrder { get { return 0; } }

        public void OnPreprocessBuild(BuildReport report)
        {
            if (report.summary.platform != BuildTarget.Android)
                return;

            string problem = Problem();
            if (problem == null)
                return;

            if (EditorPrefs.GetBool(k_AllowKey, false))
            {
                Debug.LogWarning("[Constellation] " + problem + " 서버 없이 빌드합니다(낭독·AI 이야기·카드 업로드 없음).");
                return;
            }

            throw new BuildFailedException("[Constellation] " + problem +
                " 이대로면 기기에서 낭독 음성, AI 이야기, '내 별자리 찾기' 주소가 모두 빠집니다." +
                " Assets/Data/constellation_secrets.example.json 을 Assets/Resources/constellation_secrets.json 으로 복사해 채운 뒤 다시 빌드하세요." +
                " (일부러 서버 없이 빌드하려면 메뉴 " + k_MenuPath + ")");
        }

        static string Problem()
        {
            TextAsset asset = Resources.Load<TextAsset>(AppSecrets.ResourcePath);
            if (asset == null)
                return "Resources/constellation_secrets.json 이 없습니다.";
            AppSecrets parsed = null;
            try
            {
                parsed = JsonUtility.FromJson<AppSecrets>(asset.text);
            }
            catch (System.Exception)
            {
                return "constellation_secrets.json 형식이 잘못되었습니다.";
            }
            if (parsed == null)
                return "constellation_secrets.json 형식이 잘못되었습니다.";
            parsed.workerUrl = (parsed.workerUrl ?? string.Empty).Trim();
            parsed.appToken = (parsed.appToken ?? string.Empty).Trim();
            if (!parsed.IsConfigured)
                return "constellation_secrets.json 의 서버 주소나 토큰이 비어 있습니다.";
            return null;
        }

        [MenuItem(k_MenuPath)]
        static void ToggleAllow()
        {
            EditorPrefs.SetBool(k_AllowKey, !EditorPrefs.GetBool(k_AllowKey, false));
        }

        [MenuItem(k_MenuPath, true)]
        static bool ToggleAllowValidate()
        {
            Menu.SetChecked(k_MenuPath, EditorPrefs.GetBool(k_AllowKey, false));
            return true;
        }
    }
}
