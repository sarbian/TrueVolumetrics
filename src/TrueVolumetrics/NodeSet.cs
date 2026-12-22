using System.Collections.Generic;
using UnityEngine;

namespace TrueVolumetrics
{
    /// <summary>
    /// The nodes of one view, the local world or the scaled planet. A node that is no longer wanted stays on screen until
    /// the wanted nodes over the same ground all have their mesh, so that a change of block size leaves no hole.
    /// </summary>
    internal sealed class NodeSet
    {
        private readonly CloudMaterials                 _materials;
        private readonly LayerShape                     _shape;
        private readonly GameObject                     _root;
        private readonly int                            _layer;
        private readonly float                          _scale;
        private readonly List<CloudNode>                _nodes = new List<CloudNode>();
        private readonly Dictionary<NodeKey, CloudNode> _byKey = new Dictionary<NodeKey, CloudNode>();
        private readonly List<CloudNode>                _pool  = new List<CloudNode>();

        private bool _unsettled;
        private int  _toBuild;
        private int  _toLight;

        /// <param name="layer">The Unity layer the nodes are drawn on.</param>
        /// <param name="scale">The size of a metre in that layer's space.</param>
        public NodeSet(string name, int layer, float scale, LayerShape shape, CloudMaterials materials)
        {
            _materials = materials;
            _shape     = shape;
            _layer     = layer;
            _scale     = scale;
            _root      = new GameObject("TrueVolumetrics " + name);

            Object.DontDestroyOnLoad(_root);
            _root.SetActive(false);
        }

        public bool IsEmpty => _nodes.Count == 0;

        /// <summary>How many nodes are drawn when the set is active.</summary>
        public int ShownCount { get; private set; }

        /// <summary>How many nodes wait for their mesh or for new colours, as of the last Settle and NextToLight.</summary>
        public int PendingCount => _toBuild + _toLight;

        /// <summary>How many nodes have no mesh yet, as of the last Settle.</summary>
        public int MissingCount => _toBuild;

        /// <summary>The recolouring round under way.</summary>
        public int Round { get; private set; }

        public void SetActive(bool active)
        {
            if (_root.activeSelf != active)
                _root.SetActive(active);
        }

        /// <summary>Starts a recolouring round: every node can get its turn again.</summary>
        public void StartRound() => Round++;

        /// <summary>Makes keys the wanted nodes.</summary>
        public void Want(List<NodeKey> keys)
        {
            foreach (CloudNode node in _nodes)
                node.Wanted = false;

            foreach (NodeKey key in keys)
            {
                if (!_byKey.TryGetValue(key, out CloudNode node))
                {
                    node = NewNode();
                    node.Assign(key, _shape);
                    _nodes.Add(node);
                    _byKey.Add(key, node);
                }

                node.Wanted = true;
            }

            _unsettled = true;
        }

        /// <summary>Takes back a node the worker has finished with.</summary>
        public void Finish(CloudNode node)
        {
            node.Take();

            if (!node.InView)
                return;

            _unsettled |= !node.Built;
            node.Upload();
        }

        private CloudNode NewNode()
        {
            for (int i = _pool.Count - 1; i >= 0; i--)
            {
                CloudNode node = _pool[i];

                if (node.Busy)
                    continue;

                _pool.RemoveAt(i);

                return node;
            }

            return new CloudNode(this, _materials, _root.transform, _layer, _scale);
        }

        /// <summary>Swaps nodes for their successors where these are all built.</summary>
        public void Settle()
        {
            if (!_unsettled)
                return;

            _unsettled = false;

            for (int i = _nodes.Count - 1; i >= 0; i--)
            {
                CloudNode node = _nodes[i];

                if (node.Wanted || node.Shown && HasOverlap(node, wanted: true))
                    continue;

                _nodes.RemoveAt(i);
                _byKey.Remove(node.Key);
                node.Drop();
                _pool.Add(node);
            }

            ShownCount = 0;
            _toBuild   = 0;

            foreach (CloudNode node in _nodes)
            {
                if (!node.Built)
                    _toBuild++;
                else if (!node.Shown && !HasOverlap(node, wanted: false))
                    node.Show(true);

                if (node.Shown)
                    ShownCount++;
            }
        }

        /// <summary>
        /// Whether a node over the same ground is in the way: a wanted one that has no mesh yet, or one that is not wanted
        /// and still there.
        /// </summary>
        private bool HasOverlap(CloudNode node, bool wanted)
        {
            foreach (CloudNode other in _nodes)
                if (other.Wanted == wanted && !(wanted && other.Built) && other.Key.Overlaps(node.Key))
                    return true;

            return false;
        }

        public void Place(in CloudFrame frame)
        {
            foreach (CloudNode node in _nodes)
                if (node.Shown)
                    node.Place(frame);
        }

        /// <summary>The nearest node without a mesh, or null.</summary>
        public CloudNode NextToBuild(Vec3 camera)
        {
            if (_toBuild == 0)
                return null;

            CloudNode nearest = null;
            double least = double.MaxValue;

            foreach (CloudNode node in _nodes)
                if (!node.Built && !node.Busy)
                    Nearer(node, camera, ref nearest, ref least);

            return nearest;
        }

        /// <summary>
        /// The nearest node whose colours are out of date, or null. No node gets a second turn before all the others that
        /// need one have had theirs, or the far ones would wait forever while the sun moves fast.
        /// </summary>
        public CloudNode NextToLight(in LightState light)
        {
            CloudNode nearest = null;
            double least = double.MaxValue;

            _toLight = 0;

            foreach (CloudNode node in _nodes)
            {
                if (!node.Shown || node.Busy || !node.NeedsLight(light))
                    continue;

                _toLight++;

                if (node.Round != Round)
                    Nearer(node, light.Camera, ref nearest, ref least);
            }

            if (nearest == null && _toLight > 0)
                StartRound();

            return nearest;
        }

        private static void Nearer(CloudNode node, Vec3 camera, ref CloudNode nearest, ref double least)
        {
            Vec3 offset = node.Center - camera;
            double square = Vec3.Dot(offset, offset);

            if (square >= least)
                return;

            nearest = node;
            least   = square;
        }

        /// <summary>The node on screen over the ground of key, or null.</summary>
        public CloudNode ShownOver(NodeKey key)
        {
            foreach (CloudNode node in _nodes)
                if (node.Shown && node.Key.Overlaps(key))
                    return node;

            return null;
        }

        /// <summary>Destroys every node.</summary>
        public void Clear()
        {
            foreach (CloudNode node in _nodes)
                node.Destroy();

            foreach (CloudNode node in _pool)
                node.Destroy();

            _nodes.Clear();
            _byKey.Clear();
            _pool.Clear();

            ShownCount = _toBuild = _toLight = 0;
        }

        public void Destroy()
        {
            Clear();
            Object.Destroy(_root);
        }
    }
}
