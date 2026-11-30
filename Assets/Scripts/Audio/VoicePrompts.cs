using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace Constellation
{
    /// <summary>
    /// 막혔을 때 들려주는 짧은 음성 안내("엄지와 검지로 별을 집어 보세요" 등)와, 미리 써 둔 글(진짜 별자리 이야기)의 낭독.
    /// 무인 전시라 체험자가 글자를 안 읽을 수도 있어 같은 내용을 소리로 한 번 더 전한다.
    ///
    /// 음성은 중계 서버(/tts)에서 한 번 받아 헤드셋 저장소(persistentDataPath/voice)에 WAV로 저장하고 다음부터 재사용한다.
    /// 앱을 켤 때마다 새로 받지 않으므로 체험 중에 기다리지 않고, /tts 호출 제한(분당 6회)에도 걸리지 않는다.
    /// 아직 받지 못한 문장은 조용히 건너뛴다. 받는 일은 한 번에 하나씩, 간격을 두고 한다.
    /// </summary>
    public class VoicePrompts : MonoBehaviour
    {
        [Serializable]
        class TtsRequest
        {
            public string text;
        }

        ConstellationConfig m_Config;
        AudioSource m_Source;
        readonly Dictionary<string, AudioClip> m_Clips = new Dictionary<string, AudioClip>();
        readonly Queue<string> m_Pending = new Queue<string>();
        readonly HashSet<string> m_Queued = new HashSet<string>();
        readonly HashSet<string> m_Failed = new HashSet<string>();
        Coroutine m_Worker;
        float m_NextFetchTime;
        string m_Folder;

        // /tts 호출 사이의 간격(초). 이야기 낭독(NarrationClient)이 쓸 몫을 남겨 둔다.
        const float k_FetchSpacing = 15f;

        public bool IsPlaying { get { return m_Source != null && m_Source.isPlaying; } }

        public void Init(ConstellationConfig config)
        {
            m_Config = config;
            m_Source = gameObject.AddComponent<AudioSource>();
            m_Source.playOnAwake = false;
            m_Source.spatialBlend = 0f;
            try
            {
                m_Folder = Path.Combine(Application.persistentDataPath, "voice");
                Directory.CreateDirectory(m_Folder);
            }
            catch (Exception e)
            {
                m_Folder = null;
                Debug.LogWarning("[Constellation] 음성 저장 폴더를 만들지 못했습니다: " + e.Message);
            }
        }

        bool Enabled
        {
            get { return m_Config != null && m_Config.enableVoicePrompts; }
        }

        /// <summary>
        /// 이 글들을 미리 준비해 둔다. 저장된 것은 바로 읽어 들이고, 없는 것은 차례로 받아 저장한다.
        /// </summary>
        public void Preload(IEnumerable<string> texts)
        {
            if (!Enabled || texts == null)
                return;
            foreach (string text in texts)
                Enqueue(text);
        }

        /// <summary>준비된 음성이 있으면 읽는다. 없으면 준비만 걸어 두고 false.</summary>
        public bool Play(string text, float volumeScale = 1f)
        {
            if (!Enabled || string.IsNullOrWhiteSpace(text))
                return false;
            AudioClip clip;
            if (m_Clips.TryGetValue(text, out clip) && clip != null)
            {
                m_Source.Stop();
                m_Source.clip = clip;
                m_Source.volume = Mathf.Clamp01(m_Config.narrationVolume * volumeScale);
                m_Source.Play();
                return true;
            }
            Enqueue(text);
            return false;
        }

        public bool IsReady(string text)
        {
            AudioClip clip;
            return text != null && m_Clips.TryGetValue(text, out clip) && clip != null;
        }

        public void Stop()
        {
            if (m_Source != null)
                m_Source.Stop();
        }

        void Enqueue(string text)
        {
            if (string.IsNullOrWhiteSpace(text) || m_Clips.ContainsKey(text) || m_Queued.Contains(text) || m_Failed.Contains(text))
                return;
            m_Queued.Add(text);
            m_Pending.Enqueue(text);
            if (m_Worker == null)
                m_Worker = StartCoroutine(Work());
        }

        IEnumerator Work()
        {
            while (m_Pending.Count > 0)
            {
                string text = m_Pending.Dequeue();
                string path = PathFor(text);

                // 1) 저장해 둔 것이 있으면 읽는다.
                if (path != null && File.Exists(path))
                {
                    using (UnityWebRequest load = UnityWebRequestMultimedia.GetAudioClip("file://" + path, AudioType.WAV))
                    {
                        yield return load.SendWebRequest();
                        if (load.result == UnityWebRequest.Result.Success)
                        {
                            AudioClip saved = DownloadHandlerAudioClip.GetContent(load);
                            if (saved != null && saved.length > 0.1f)
                            {
                                m_Clips[text] = saved;
                                m_Queued.Remove(text);
                                continue;
                            }
                        }
                    }
                }

                // 2) 없으면 서버에서 받는다(간격을 둔다).
                AppSecrets secrets = AppSecrets.Load();
                if (!secrets.IsConfigured)
                {
                    m_Queued.Remove(text);
                    m_Failed.Add(text);
                    continue;
                }
                while (Time.realtimeSinceStartup < m_NextFetchTime)
                    yield return null;
                m_NextFetchTime = Time.realtimeSinceStartup + k_FetchSpacing;

                TtsRequest body = new TtsRequest();
                body.text = text;
                string url = secrets.Url("/tts");
                using (UnityWebRequest request = new UnityWebRequest(url, UnityWebRequest.kHttpVerbPOST))
                {
                    request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(JsonUtility.ToJson(body)));
                    request.downloadHandler = new DownloadHandlerAudioClip(url, AudioType.WAV);
                    request.SetRequestHeader("Content-Type", "application/json");
                    request.SetRequestHeader("X-App-Token", secrets.appToken);
                    request.SetRequestHeader("X-Device-Id", AiClient.DeviceId());
                    request.timeout = Mathf.CeilToInt(m_Config.narrationTimeoutSeconds) + 4;
                    yield return request.SendWebRequest();

                    m_Queued.Remove(text);
                    if (request.result == UnityWebRequest.Result.Success && request.responseCode == 200)
                    {
                        AudioClip clip = DownloadHandlerAudioClip.GetContent(request);
                        if (clip != null && clip.length > 0.1f)
                        {
                            m_Clips[text] = clip;
                            Save(clip, path);
                        }
                    }
                    else if (request.responseCode == 429)
                    {
                        // 호출 제한: 잠시 뒤에 다시 시도한다.
                        m_NextFetchTime = Time.realtimeSinceStartup + 60f;
                        m_Queued.Add(text);
                        m_Pending.Enqueue(text);
                    }
                    else
                    {
                        // 이번 실행에서는 다시 시도하지 않는다(다음 실행 때 다시 받는다).
                        m_Failed.Add(text);
                        if (m_Config.logStateChanges)
                            Debug.Log("[Constellation] 음성 안내 받기 실패: " + request.responseCode + " " + request.result);
                    }
                }
            }
            m_Worker = null;
        }

        string PathFor(string text)
        {
            if (m_Folder == null)
                return null;
            // 글과 목소리 설정이 같으면 같은 파일 이름이 되도록 글을 해시한다.
            unchecked
            {
                ulong hash = 1469598103934665603UL;
                string key = "v1|" + text;
                for (int i = 0; i < key.Length; i++)
                {
                    hash ^= key[i];
                    hash *= 1099511628211UL;
                }
                return Path.Combine(m_Folder, hash.ToString("x16") + ".wav");
            }
        }

        // 16비트 PCM WAV로 저장한다.
        static void Save(AudioClip clip, string path)
        {
            if (path == null || clip == null)
                return;
            try
            {
                float[] samples = new float[clip.samples * clip.channels];
                if (!clip.GetData(samples, 0))
                    return;
                using (FileStream stream = new FileStream(path + ".tmp", FileMode.Create))
                using (BinaryWriter writer = new BinaryWriter(stream))
                {
                    int dataBytes = samples.Length * 2;
                    writer.Write(Encoding.ASCII.GetBytes("RIFF"));
                    writer.Write(36 + dataBytes);
                    writer.Write(Encoding.ASCII.GetBytes("WAVE"));
                    writer.Write(Encoding.ASCII.GetBytes("fmt "));
                    writer.Write(16);
                    writer.Write((short)1);
                    writer.Write((short)clip.channels);
                    writer.Write(clip.frequency);
                    writer.Write(clip.frequency * clip.channels * 2);
                    writer.Write((short)(clip.channels * 2));
                    writer.Write((short)16);
                    writer.Write(Encoding.ASCII.GetBytes("data"));
                    writer.Write(dataBytes);
                    for (int i = 0; i < samples.Length; i++)
                        writer.Write((short)Mathf.Clamp(Mathf.RoundToInt(samples[i] * 32767f), -32768, 32767));
                }
                if (File.Exists(path))
                    File.Delete(path);
                File.Move(path + ".tmp", path);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Constellation] 음성 안내를 저장하지 못했습니다: " + e.Message);
            }
        }
    }
}
