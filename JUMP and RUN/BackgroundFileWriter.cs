using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace JUMP_and_RUN
{
    // Debounced saves submit immutable snapshots. No game/profile state is read
    // on the worker, and explicit saves wait before writing a newer snapshot.
    internal static class BackgroundFileWriter
    {
        internal sealed class Request
        {
            internal string Path;
            internal string[] Lines;
            internal bool Succeeded;
            internal volatile bool Completed;
        }
        private static readonly object Sync = new object();
        private static readonly Dictionary<string, Request> Pending = new Dictionary<string, Request>(StringComparer.OrdinalIgnoreCase);
        private static Task _worker;
        internal static Action<string, string[]> WriteOverride = null;

        internal static Request Enqueue(string path, string[] lines)
        {
            var request = new Request { Path = path, Lines = lines };
            lock (Sync)
            {
                if (Pending.TryGetValue(path, out var replaced)) replaced.Completed = true;
                Pending[path] = request;
                if (_worker == null) _worker = Task.Run((Action)Run);
            }
            return request;
        }

        private static void Run()
        {
            while (true)
            {
                Request request;
                lock (Sync)
                {
                    if (Pending.Count == 0) { _worker = null; return; }
                    var first = Pending.First(); request = first.Value; Pending.Remove(first.Key);
                }
                try
                {
                    var write = WriteOverride;
                    if (write != null) write(request.Path, request.Lines);
                    else PlayerProfiles.WriteAllLines(request.Path, request.Lines);
                    request.Succeeded = true;
                }
                catch { request.Succeeded = false; }
                finally { request.Completed = true; }
            }
        }

        internal static void Flush()
        {
            while (true)
            {
                Task worker;
                lock (Sync) worker = _worker;
                if (worker == null) return;
                worker.GetAwaiter().GetResult();
            }
        }
    }
}
