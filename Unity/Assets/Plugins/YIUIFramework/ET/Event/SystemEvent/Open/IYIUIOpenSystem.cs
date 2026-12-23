using System;

namespace ET
{
    public interface IYIUIOpenParam
    {
    }

    public interface IYIUIOpen
    {
        ETTask<bool> OnOpen();
    }

    public interface IYIUIOpen<A> : IYIUIOpenParam
    {
        ETTask<bool> OnOpen(A data1);
    }

    public interface IYIUIOpen<A, B> : IYIUIOpenParam
    {
        ETTask<bool> OnOpen(A data1, B data2);
    }

    public interface IYIUIOpen<A, B, C> : IYIUIOpenParam
    {
        ETTask<bool> OnOpen(A data1, B data2, C data3);
    }

    public interface IYIUIOpen<A, B, C, D> : IYIUIOpenParam
    {
        ETTask<bool> OnOpen(A data1, B data2, C data3, D data4);
    }

    public interface IYIUIOpen<A, B, C, D, E> : IYIUIOpenParam
    {
        ETTask<bool> OnOpen(A data1, B data2, C data3, D data4, E data5);
    }
}