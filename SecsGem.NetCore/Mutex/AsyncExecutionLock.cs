namespace SecsGem.NetCore.Mutex
{
    internal sealed class AsyncExecutionLock
    {
        private readonly SemaphoreSlim _semaphore = new(1, 1);

        public async Task ExecuteAsync(Func<Task> action)
        {
            await _semaphore.WaitAsync();

            try
            {
                await action.Invoke();
            }
            finally
            {
                _semaphore.Release();
            }
        }
    }
}