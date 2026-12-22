using System;
using System.Collections.Generic;
using System.Threading;

namespace TrueVolumetrics
{
    /// <summary>
    /// The one thread that works out the nodes' cells, faces and colours. It owns the cloud field, whose constructor is
    /// its first job. A node belongs to it from Add until TryTake returns it.
    /// </summary>
    internal sealed class CloudWorker : IDisposable
    {
        private const int StopTimeoutMs = 1000;

        private readonly object           _gate = new object();
        private readonly Queue<CloudNode> _todo = new Queue<CloudNode>(16);
        private readonly Queue<CloudNode> _done = new Queue<CloudNode>(16);
        private readonly Func<CloudField> _createField;
        private readonly Thread           _thread;

        private volatile CloudField _field;

        private bool      _stop;
        private Exception _failure;

        public CloudWorker(Func<CloudField> createField)
        {
            _createField = createField;
            _thread      = new Thread(Run) { Name = "TrueVolumetrics", IsBackground = true, Priority = ThreadPriority.BelowNormal };
            _thread.Start();
        }

        /// <summary>The field, or null while the thread still makes it. Any thread may read it: it never changes.</summary>
        public CloudField Field => _field;

        /// <summary>What stopped the thread, or null while it runs.</summary>
        public Exception Failure
        {
            get
            {
                lock (_gate)
                    return _failure;
            }
        }

        public void Add(CloudNode node)
        {
            lock (_gate)
            {
                _todo.Enqueue(node);
                Monitor.Pulse(_gate);
            }
        }

        public bool TryTake(out CloudNode node)
        {
            lock (_gate)
            {
                node = _done.Count > 0 ? _done.Dequeue() : null;

                return node != null;
            }
        }

        public void Dispose()
        {
            lock (_gate)
            {
                _stop = true;
                Monitor.Pulse(_gate);
            }

            _thread.Join(StopTimeoutMs);
        }

        private void Run()
        {
            try
            {
                CloudField field = _createField();
                var geometry = new NodeGeometry();

                _field = field;

                while (true)
                {
                    CloudNode node;

                    lock (_gate)
                    {
                        while (_todo.Count == 0 && !_stop)
                            Monitor.Wait(_gate);

                        if (_stop)
                            return;

                        node = _todo.Dequeue();
                    }

                    node.Compute(field, geometry);

                    lock (_gate)
                        _done.Enqueue(node);
                }
            }
            catch (Exception e)
            {
                lock (_gate)
                    _failure = e;
            }
        }
    }
}
