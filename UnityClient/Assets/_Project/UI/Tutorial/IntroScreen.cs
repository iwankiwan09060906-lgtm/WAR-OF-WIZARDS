// 인트로 영상 — 처음 로그인한 계정만 본다 (C01 로그인 → 인트로 → 튜토리얼). 끝나거나 "건너뛰기"를 누르면 튜토리얼.
//   기존 계정은 MetaFlow.ShowEntry 가 영상 · 튜토리얼 없이 바로 로비로 보낸다.
//   영상 파일: UI/Resources/Intro.mp4 (H.264 720p). 없으면 바로 튜토리얼.

using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

namespace SpellboundVR.UI
{
    public sealed class IntroScreen : MetaScreen
    {
        private VideoPlayer _player;
        private RenderTexture _rt;
        private bool _done;

        public override string Title => null;
        public override bool ShowBackToLobby => false;

        protected override void OnOpen()
        {
            _done = false;
            var clip = Resources.Load<VideoClip>("Intro");
            if (clip == null)
            {
                _done = true; // Tick 에서 튜토리얼로 (Open 도중에 화면을 바꾸지 않는다)
                return;
            }
            _rt = new RenderTexture((int)clip.width, (int)clip.height, 0);
            var go = new GameObject("[IntroVideo]");
            var audio = go.AddComponent<AudioSource>();
            audio.spatialBlend = 0f;
            _player = go.AddComponent<VideoPlayer>();
            _player.playOnAwake = false;
            _player.clip = clip;
            _player.renderMode = VideoRenderMode.RenderTexture;
            _player.targetTexture = _rt;
            _player.audioOutputMode = VideoAudioOutputMode.AudioSource;
            _player.EnableAudioTrack(0, true);
            _player.SetTargetAudioSource(0, audio);
            _player.loopPointReached += _ => _done = true;
            _player.errorReceived += (_, msg) =>
            {
                Debug.LogWarning("[Intro] 영상 재생 실패: " + msg);
                _done = true;
            };
            _player.Play();
            Audio.SoundManager.MusicMuted = true;
        }

        protected override void OnClose()
        {
            Audio.SoundManager.MusicMuted = false;
            if (_player != null) Object.Destroy(_player.gameObject);
            if (_rt != null) Object.Destroy(_rt);
            _player = null;
            _rt = null;
        }

        protected override void Build(RectTransform body)
        {
            UiKit.Stretch(UiKit.Panel(body, Color.black, null, "Black").rectTransform, -48, -30, -48, -30);
            if (_rt != null)
            {
                var go = new GameObject("Video", typeof(RectTransform), typeof(RawImage), typeof(AspectRatioFitter));
                go.transform.SetParent(body, false);
                var img = go.GetComponent<RawImage>();
                img.texture = _rt;
                img.raycastTarget = false;
                UiKit.Stretch((RectTransform)go.transform);
                var fit = go.GetComponent<AspectRatioFitter>();
                fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
                fit.aspectRatio = (float)_rt.width / _rt.height;
            }
            var skip = UiKit.Button(body, "건너뛰기 ▶", BtnStyle.Ghost, Finish, 240, 60);
            UiKit.Anchor((RectTransform)skip.transform, Vector2.one, Vector2.one, new Vector2(-240, -60), Vector2.zero);
        }

        public override void Tick(float dt)
        {
            if (_done) Finish();
        }

        private void Finish()
        {
            if (!IsOpen) return;
            _done = false;
            Ui.Go(MetaScreenId.Tutorial);
        }
    }
}
