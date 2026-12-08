using System.Collections;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.Video;

/// <summary>
/// Small runtime media helper for Unity WebGL. Supply HTTPS URLs (or URLs
/// under StreamingAssets) and call Play methods from a user-click/tap handler.
/// </summary>
public class WebGLMediaLoader : MonoBehaviour
{
    [SerializeField] private AudioType audioType = AudioType.OGGVORBIS;

    private AudioClip loadedAudio;
    private AudioSource loadedAudioSource;
    private VideoPlayer preparedVideo;

    /// <summary>Downloads audio and assigns it to the supplied AudioSource.</summary>
    public void LoadAudio(string url, AudioSource target)
    {
        if (string.IsNullOrWhiteSpace(url) || target == null)
        {
            Debug.LogError("WebGLMediaLoader: provide an audio URL and AudioSource.");
            return;
        }

        StartCoroutine(LoadAudioRoutine(url, target));
    }

    private IEnumerator LoadAudioRoutine(string url, AudioSource target)
    {
        using (UnityWebRequest request = UnityWebRequestMultimedia.GetAudioClip(url, audioType))
        {
            yield return request.SendWebRequest();
            if (request.result != UnityWebRequest.Result.Success)
            {
                Debug.LogError("Audio load failed: " + request.error + " (" + url + ")");
                yield break;
            }

            loadedAudio = DownloadHandlerAudioClip.GetContent(request);
            loadedAudioSource = target;
            loadedAudioSource.clip = loadedAudio;
        }
    }

    /// <summary>Call this directly from a UI button/tap for browser audio policies.</summary>
    public void PlayLoadedAudioFromUserAction()
    {
        if (loadedAudioSource == null || loadedAudio == null)
        {
            Debug.LogWarning("Load audio before trying to play it.");
            return;
        }

        loadedAudioSource.Play();
    }

    /// <summary>Sets the URL and prepares a VideoPlayer; it does not autoplay.</summary>
    public void PrepareVideo(string url, VideoPlayer target)
    {
        if (string.IsNullOrWhiteSpace(url) || target == null)
        {
            Debug.LogError("WebGLMediaLoader: provide a video URL and VideoPlayer.");
            return;
        }

        preparedVideo = target;
        preparedVideo.source = VideoSource.Url;
        preparedVideo.url = url;
        preparedVideo.Prepare();
    }

    /// <summary>Call from a UI button/tap after preparation completes.</summary>
    public void PlayPreparedVideoFromUserAction()
    {
        if (preparedVideo == null || !preparedVideo.isPrepared)
        {
            Debug.LogWarning("Wait for VideoPlayer.prepareCompleted before playing the video.");
            return;
        }

        preparedVideo.Play();
    }
}
