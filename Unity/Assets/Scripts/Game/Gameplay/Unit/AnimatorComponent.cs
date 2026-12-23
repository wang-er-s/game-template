using System;
using System.Collections.Generic;
using UnityEngine;

namespace ET
{
	public enum MotionType
	{
		None,
		Idle,
		Run,
	}

	[ComponentOf]
	public class AnimatorComponent : Entity, IAwake, IUpdate, IDestroy
	{
		private Dictionary<string, AnimationClip> animationClips = new();
		private HashSet<string> parameter = new();

		private MotionType motionType;
		private float motionSpeed;
		private bool isStop;
		private float stopSpeed;
		private Animator animator;

		void IAwake.Awake()
		{
			this.BindAnimator();
		}

		void IUpdate.Update()
		{
			if (this.isStop || this.animator == null)
			{
				return;
			}

			if (this.motionType == MotionType.None)
			{
				return;
			}

			try
			{
				this.animator.SetFloat("MotionSpeed", this.motionSpeed);
				this.animator.SetTrigger(this.motionType.ToString());
				this.motionSpeed = 1;
				this.motionType = MotionType.None;
			}
			catch (Exception ex)
			{
				throw new Exception($"动作播放失败: {this.motionType}", ex);
			}
		}

		void IDestroy.Destroy()
		{
			this.animationClips?.Clear();
			this.parameter?.Clear();
			this.animator = null;
			this.motionType = MotionType.None;
			this.motionSpeed = 0;
			this.isStop = false;
			this.stopSpeed = 0;
		}

		public void BindAnimator()
		{
			this.animationClips ??= new();
			this.parameter ??= new();
			this.animationClips.Clear();
			this.parameter.Clear();
			this.animator = null;

			Animator targetAnimator = this.GetParent<Unit>()?.GameObject?.GetComponent<Animator>();

			if (targetAnimator == null)
			{
				return;
			}

			if (targetAnimator.runtimeAnimatorController == null)
			{
				return;
			}

			if (targetAnimator.runtimeAnimatorController.animationClips == null)
			{
				return;
			}

			this.animator = targetAnimator;
			foreach (AnimationClip animationClip in targetAnimator.runtimeAnimatorController.animationClips)
			{
				this.animationClips[animationClip.name] = animationClip;
			}
			foreach (AnimatorControllerParameter animatorControllerParameter in targetAnimator.parameters)
			{
				this.parameter.Add(animatorControllerParameter.name);
			}
		}

		public bool HasParameter(string name)
		{
			return this.animator != null && this.parameter != null && this.parameter.Contains(name);
		}

		public void PlayInTime(MotionType motionType, float time)
		{
			if (this.animator == null)
			{
				return;
			}

			if (!this.animationClips.TryGetValue(motionType.ToString(), out AnimationClip animationClip))
			{
				throw new Exception($"找不到该动作: {motionType}");
			}

			float speed = animationClip.length / time;
			if (speed < 0.01f || speed > 1000f)
			{
				Log.Error($"motionSpeed数值异常, {speed}, 此动作跳过");
				return;
			}
			this.motionType = motionType;
			this.motionSpeed = speed;
		}

		public void Play(MotionType motionType, float speed = 1f)
		{
			if (this.animator == null || !this.HasParameter(motionType.ToString()))
			{
				return;
			}
			this.motionType = motionType;
			this.motionSpeed = speed;
		}

		public float AnimationTime(MotionType motionType)
		{
			if (!this.animationClips.TryGetValue(motionType.ToString(), out AnimationClip animationClip))
			{
				throw new Exception($"找不到该动作: {motionType}");
			}
			return animationClip.length;
		}

		public void PauseAnimator()
		{
			if (this.isStop)
			{
				return;
			}
			this.isStop = true;

			if (this.animator == null)
			{
				return;
			}
			this.stopSpeed = this.animator.speed;
			this.animator.speed = 0;
		}

		public void RunAnimator()
		{
			if (!this.isStop)
			{
				return;
			}

			this.isStop = false;

			if (this.animator == null)
			{
				return;
			}
			this.animator.speed = this.stopSpeed;
		}

		public void SetBoolValue(string name, bool state)
		{
			if (this.animator == null || !this.HasParameter(name))
			{
				return;
			}

			this.animator.SetBool(name, state);
		}

		public void SetFloatValue(string name, float state)
		{
			if (this.animator == null || !this.HasParameter(name))
			{
				return;
			}

			this.animator.SetFloat(name, state);
		}

		public void SetIntValue(string name, int value)
		{
			if (this.animator == null || !this.HasParameter(name))
			{
				return;
			}

			this.animator.SetInteger(name, value);
		}

		public void SetTrigger(string name)
		{
			if (this.animator == null || !this.HasParameter(name))
			{
				return;
			}

			this.animator.SetTrigger(name);
		}

		public void SetAnimatorSpeed(float speed)
		{
			if (this.animator == null)
			{
				return;
			}

			this.stopSpeed = this.animator.speed;
			this.animator.speed = speed;
		}

		public void ResetAnimatorSpeed()
		{
			if (this.animator == null)
			{
				return;
			}

			this.animator.speed = this.stopSpeed;
		}
	}
}
