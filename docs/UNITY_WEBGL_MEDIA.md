# Unity WebGL media loading (small integration note)

`asset/script/WebGLMediaLoader.cs` is a small runtime helper for loading an audio clip with `UnityWebRequestMultimedia` and preparing a `VideoPlayer` from a URL.

## Add it to a Unity project

1. Copy the script into the Unity project's `Assets/Scripts/` folder (the repository's `asset/script/` folder is not itself Unity's capitalized `Assets/` project folder).
2. Add `WebGLMediaLoader` to a scene GameObject. Assign an `AudioSource` and `VideoPlayer` to your own UI/controller, then call `LoadAudio(url, audioSource)` or `PrepareVideo(url, videoPlayer)`.
3. Connect `PlayLoadedAudioFromUserAction()` and `PlayPreparedVideoFromUserAction()` to buttons/tap handlers. Browsers often require playback to start from a user gesture. For video, wait for the `VideoPlayer.prepareCompleted` event before calling the play method.
4. Use HTTPS for hosted media. The media host must permit cross-origin requests (CORS) when it differs from the Unity WebGL page's origin. Use browser-supported audio/video formats and test on the target browsers.

For files in `StreamingAssets`, pass a URL formed from `Application.streamingAssetsPath` and the filename; do not assume WebGL `StreamingAssets` is a normal local filesystem path. This helper does not create missing media assets, configure scenes, or handle camera/microphone permissions.
