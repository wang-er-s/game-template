using System;

namespace ET
{
    public interface IAwake
    {
        void Awake();
    }

    public interface IAwake<A>
    {
        void Awake(A arg1);
    }

    public interface IAwake<A, B>
    {
        void Awake(A arg1, B arg2);
    }

    public interface IAwake<A, B, C>
    {
        void Awake(A arg1, B arg2, C arg3);
    }

    public interface IAwake<A, B, C, D>
    {
        void Awake(A arg1, B arg2, C arg3, D arg4);
    }

    public interface IStart
    {
        void Start();
    }
}