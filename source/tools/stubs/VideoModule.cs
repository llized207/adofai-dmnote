// 컴파일 전용 스텁: UnityEngine.VideoModule 의 공개 이름만 (실행 때는 게임에 든 진짜 DLL을 써요).
using System;
using System.Reflection;
[assembly: AssemblyVersion("0.0.0.0")]
namespace UnityEngine.Video
{
    public enum VideoRenderMode { CameraFarPlane, CameraNearPlane, RenderTexture, MaterialOverride, APIOnly }
    public enum VideoSource { VideoClip, Url }
    public enum VideoAudioOutputMode { None, AudioSource, Direct, APIOnly }
    public sealed class VideoPlayer : Behaviour
    {
        public delegate void EventHandler(VideoPlayer source);
        public delegate void ErrorEventHandler(VideoPlayer source, string message);
        public event ErrorEventHandler errorReceived { add { } remove { } }
        public VideoSource source { get; set; }
        public string url { get; set; }
        public VideoRenderMode renderMode { get; set; }
        public VideoAudioOutputMode audioOutputMode { get; set; }
        public Texture texture { get { return null; } }
        public bool isPrepared { get { return false; } }
        public bool isPlaying { get { return false; } }
        public bool isLooping { get; set; }
        public bool playOnAwake { get; set; }
        public bool waitForFirstFrame { get; set; }
        public bool skipOnDrop { get; set; }
        public float playbackSpeed { get; set; }
        public double time { get; set; }
        public double length { get { return 0; } }
        public long frame { get; set; }
        public ushort audioTrackCount { get { return 0; } }
        public void Prepare() { }
        public void Play() { }
        public void Pause() { }
        public void Stop() { }
        public void SetDirectAudioVolume(ushort trackIndex, float volume) { }
        public void SetDirectAudioMute(ushort trackIndex, bool mute) { }
    }
}
