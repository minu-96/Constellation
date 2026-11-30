using System;
using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace Constellation
{
    /// <summary>
    /// 진짜 별자리를 찾은 기록을 중계 서버(POST /real)에 남기고 "몇 번째로 찾았는지"를 받는다.
    /// 올리는 것은 별자리 id와 찾은 방향(말)뿐이다. 이야기와 모양은 서버가 이미 가지고 있다.
    /// 실패하면 번호 없이 끝낸다(체험은 그대로 이어진다).
    /// </summary>
    public class RealRecordService : MonoBehaviour
    {
        [Serializable]
        class RecordRequest
        {
            public string constellation;
            public string direction;
        }

        [Serializable]
        class RecordResponse
        {
            public int number;
            public int count;
        }

        ConstellationConfig m_Config;
        Coroutine m_Upload;
        int m_Id;

        public bool IsSettled { get; private set; }
        /// <summary>이 별자리를 찾은 순서(1부터). 받지 못했으면 0.</summary>
        public int Number { get; private set; }

        public void Init(ConstellationConfig config)
        {
            m_Config = config;
        }

        public void Record(string constellationId, string direction)
        {
            Clear();
#if UNITY_EDITOR
            // 스크린샷 촬영 중에는 실제 기록(몇 번째로 찾았는지)을 늘리지 않고 그럴듯한 번호만 보여 준다.
            if (ScreenshotDirector.Active)
            {
                Number = 128;
                IsSettled = true;
                return;
            }
#endif
            AppSecrets secrets = AppSecrets.Load();
            if (!secrets.IsConfigured || string.IsNullOrEmpty(constellationId))
            {
                IsSettled = true;
                return;
            }
            m_Id++;
            m_Upload = StartCoroutine(Upload(m_Id, secrets, constellationId, direction));
        }

        public void Clear()
        {
            m_Id++;
            if (m_Upload != null)
            {
                StopCoroutine(m_Upload);
                m_Upload = null;
            }
            IsSettled = false;
            Number = 0;
        }

        IEnumerator Upload(int id, AppSecrets secrets, string constellationId, string direction)
        {
            RecordRequest body = new RecordRequest();
            body.constellation = constellationId;
            body.direction = direction ?? string.Empty;
            using (UnityWebRequest request = new UnityWebRequest(secrets.Url("/real"), UnityWebRequest.kHttpVerbPOST))
            {
                request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(JsonUtility.ToJson(body)));
                request.downloadHandler = new DownloadHandlerBuffer();
                request.SetRequestHeader("Content-Type", "application/json");
                request.SetRequestHeader("X-App-Token", secrets.appToken);
                request.SetRequestHeader("X-Device-Id", AiClient.DeviceId());
                request.timeout = Mathf.CeilToInt(m_Config.cardUploadTimeoutSeconds) + 1;
                yield return request.SendWebRequest();

                if (id != m_Id)
                    yield break;
                int number = 0;
                if (request.result == UnityWebRequest.Result.Success && request.responseCode == 200)
                {
                    try
                    {
                        RecordResponse response = JsonUtility.FromJson<RecordResponse>(request.downloadHandler.text);
                        number = response != null ? Mathf.Max(0, response.number) : 0;
                    }
                    catch (Exception)
                    {
                        number = 0;
                    }
                }
                else if (m_Config.logStateChanges)
                {
                    Debug.Log("[Constellation] 찾은 기록 올리기 실패: " + request.responseCode + " " + request.result);
                }
                Number = number;
                IsSettled = true;
                m_Upload = null;
            }
        }
    }
}
