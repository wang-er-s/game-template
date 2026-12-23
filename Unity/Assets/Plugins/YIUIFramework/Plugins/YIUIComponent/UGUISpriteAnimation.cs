using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace YIUIFramework
{
    [RequireComponent(typeof(Image))]
    public class UGUISpriteAnimation : MonoBehaviour
    {
        private Image imageSource;
        private int mCurFrame = 0;
        private float mDelta = 0;
        [SerializeField]
        private float fps = 5;
        [SerializeField]
        private List<Sprite> spriteFrames;
        public bool IsPlaying { get; private set; }
        [SerializeField]
        private bool forward = true;
        [SerializeField]
        private bool autoPlay = true;
        [SerializeField]
        private bool loop = true;
        [SerializeField]
        private float interval = 0;
        private Action onFinish;
        public int FrameCount
        {
            get { return spriteFrames.Count; }
        }

        void Awake()
        {
            imageSource = GetComponent<Image>();
        }

        void Start()
        {
            if (autoPlay)
            {
                Play(null);
            }
        }

        private void SetSprite(int idx)
        {
            imageSource.sprite = spriteFrames[idx];
        }

        public void Play(Action onFinish)
        {
            this.onFinish = onFinish;
            mCurFrame = 0;
            IsPlaying = true;
            forward = true;
        }

        public void PlayReverse()
        {
            IsPlaying = true;
            forward = false;
        }

        void Update()
        {
            if (!IsPlaying || 0 == FrameCount)
            {
                return;
            }
            mDelta += Time.deltaTime;
            if (mCurFrame == FrameCount - 1 && mDelta < interval)
            {
                return;
            }
            if (mDelta > 1 / fps)
            {
                mDelta = 0;
                if (forward)
                {
                    mCurFrame++;
                }
                else
                {
                    mCurFrame--;
                }
                if (mCurFrame >= FrameCount)
                {
                    if (loop)
                    {
                        mCurFrame = 0;
                    }
                    else
                    {
                        IsPlaying = false;
                        onFinish?.Invoke();
                        return;
                    }
                }
                else if (mCurFrame < 0)
                {
                    if (loop)
                    {
                        mCurFrame = FrameCount - 1;
                    }
                    else
                    {
                        IsPlaying = false;
                        onFinish?.Invoke();
                        return;
                    }
                }
                SetSprite(mCurFrame);
            }
        }

        public void Pause()
        {
            IsPlaying = false;
        }

        public void Resume()
        {
            if (!IsPlaying)
            {
                IsPlaying = true;
            }
        }

        public void Stop()
        {
            mCurFrame = 0;
            SetSprite(mCurFrame);
            IsPlaying = false;
        }

        public void Rewind()
        {
            mCurFrame = 0;
            SetSprite(mCurFrame);
            Play(null);
        }
    }
}