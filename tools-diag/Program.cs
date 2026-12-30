var item = new Item();
var log = new (int Before, int After, long Bytes, int Thread)[60];
for (var i = 0; i < 20; i++) Once(i, 0);
for (var i = 20; i < 24; i++) { Thread.Sleep(25_000); Once(i, 0); }        // idle past the pool's 20 s, so its threads have gone
for (var i = 24; i < 30; i++) Once(i, 0);
ThreadPool.UnsafeQueueUserWorkItem(_ => Thread.Sleep(3000), null); Thread.Sleep(100);
for (var i = 30; i < 36; i++) Once(i, 0);                                    // one worker held busy: the next hand-over needs another
for (var i = 0; i < 36; i++) Console.WriteLine($"DIAG pool {i}: threads {log[i].Before}->{log[i].After} bytes {log[i].Bytes} ran on {log[i].Thread}");
void Once(int i, int _) {
    var n = ThreadPool.ThreadCount; item.Done = false;
    var b = GC.GetTotalAllocatedBytes(true);
    ThreadPool.UnsafeQueueUserWorkItem(item, false);
    while (!Volatile.Read(ref item.Done)) Thread.Sleep(0);
    Thread.Sleep(20);
    var a = GC.GetTotalAllocatedBytes(true);
    log[i] = (n, ThreadPool.ThreadCount, a - b, item.Thread);
}
sealed class Item : IThreadPoolWorkItem { public bool Done; public int Thread; public void Execute() { Thread = Environment.CurrentManagedThreadId; Volatile.Write(ref Done, true); } }
