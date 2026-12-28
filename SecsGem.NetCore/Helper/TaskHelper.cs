namespace SecsGem.NetCore.Helper
{
    public static class TaskHelper
    {
        public static async Task WaitFor(Func<bool> condition, int maxRety, int retryDelay, CancellationToken token = default)
        {
            var retryCount = 0;
            while (retryCount < maxRety)
            {
                token.ThrowIfCancellationRequested();
                if (condition()) return;
                retryCount++;
                await Task.Delay(retryDelay, token);
            }

            throw new TimeoutException("Retry Timeout");
        }
    }
}