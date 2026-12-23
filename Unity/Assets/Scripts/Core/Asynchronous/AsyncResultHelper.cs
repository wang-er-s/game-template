using System;
using System.Collections.Generic;

namespace ET
{
    public static class AsyncResultHelper
    {
        private class AsyncBlocker : IPool, IDisposable
        {
            private int count;

            private ETTask<IAsyncResult> tcs;
            
            public static AsyncBlocker Create(int count)
            {
                // AsyncBlocker result = ObjectPool.Instance.Fetch<AsyncBlocker>();
                AsyncBlocker result = new AsyncBlocker();
                result.count = count;
                return result;
            }
            
            public async ETTask RunSubCoroutineAsync(IAsyncResult task)
            {
                try
                {
                    await task;
                }
                finally
                {
                    --this.count;
                
                    if (this.count <= 0 && this.tcs != null)
                    {
                        var t = this.tcs;
                        this.tcs = null;
                        t.SetResult(task);
                    }
                }
            }

            public async ETTask<IAsyncResult> WaitAsync()
            {
                if (this.count <= 0)
                {
                    return null;
                }
                this.tcs = ETTask<IAsyncResult>.Create(true);
                return await tcs;
            }

            public bool IsFromPool { get; set; }
            void IPool.OnFree()
            {
                this.tcs = null;
            }

            public void Dispose()
            {
                ObjectPool.Instance.Recycle(this);
            }
        } 
        
        public static async IAsyncResult<IAsyncResult> WaitAny(List<IAsyncResult> results)
        {
            var blocker = AsyncBlocker.Create(1); 
            foreach (IAsyncResult result in results)
            {
                blocker.RunSubCoroutineAsync(result).NoContext();
            }
            
            return await blocker.WaitAsync();
        }
        
        public static async IAsyncResult WaitAll(ListComponent<IAsyncResult> results)
        {
            var blocker = AsyncBlocker.Create(results.Count); 
            foreach (IAsyncResult result in results)
            {
                blocker.RunSubCoroutineAsync(result).NoContext();
            }
            
            await blocker.WaitAsync();
        } 
    }
}