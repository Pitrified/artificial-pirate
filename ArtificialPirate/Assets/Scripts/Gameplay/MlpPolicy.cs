namespace Game.Gameplay
{
    using System;
    using UnityEngine;

    /// <summary>
    /// A captain trained in the simulator, as Tools/sim/sim/export.py writes it (format
    /// <c>mlp-policy-v1</c>): dense layers <c>y = x W + b</c>, tanh after each hidden layer and on the
    /// output, which is the action. Only dense layers and tanh are read (a network that needs
    /// more goes through Unity's Inference Engine instead). <see cref="Act"/>
    /// allocates nothing; its buffers are made when the file is read.
    /// </summary>
    public sealed class MlpPolicy
    {
        /// <summary>The export format this reads.</summary>
        public const string Format = "mlp-policy-v1";

        private const string Tanh = "tanh";

        private readonly float[][] _weights;
        private readonly float[][] _biases;
        private readonly int[] _sizes;
        private readonly string[] _observation;
        private readonly double[] _a;
        private readonly double[] _b;

        private MlpPolicy(int[] sizes, float[][] weights, float[][] biases, string[] observation, float decisionSeconds)
        {
            _sizes = sizes;
            _weights = weights;
            _biases = biases;
            _observation = observation;
            DecisionSeconds = decisionSeconds;
            int widest = 0;
            foreach (int size in sizes)
            {
                widest = Math.Max(widest, size);
            }
            _a = new double[widest];
            _b = new double[widest];
        }

        /// <summary>How many numbers it observes.</summary>
        public int Inputs => _sizes[0];

        /// <summary>How many numbers it acts with.</summary>
        public int Outputs => _sizes[_sizes.Length - 1];

        /// <summary>How long each action is held, in seconds of game time.</summary>
        public float DecisionSeconds { get; }

        /// <summary>The name of observation <paramref name="index"/>, as the simulator lists it.</summary>
        public string ObservationName(int index) => _observation[index];

        /// <summary>
        /// The action for <paramref name="observation"/> (scaled as the file says), written to
        /// <paramref name="action"/>, each in [-1, 1].
        /// </summary>
        public void Act(float[] observation, float[] action)
        {
            if (observation == null || observation.Length < Inputs)
            {
                throw new ArgumentException($"needs {Inputs} observations", nameof(observation));
            }
            if (action == null || action.Length < Outputs)
            {
                throw new ArgumentException($"needs room for {Outputs} actions", nameof(action));
            }
            double[] x = _a;
            double[] y = _b;
            for (int i = 0; i < Inputs; i++)
            {
                x[i] = observation[i];
            }
            for (int layer = 0; layer < _weights.Length; layer++)
            {
                int inputs = _sizes[layer];
                int outputs = _sizes[layer + 1];
                float[] w = _weights[layer];
                float[] b = _biases[layer];
                for (int o = 0; o < outputs; o++)
                {
                    double sum = b[o];
                    for (int i = 0; i < inputs; i++)
                    {
                        sum += x[i] * w[i * outputs + o];
                    }
                    // tanh after every hidden layer, and on the last as the action's squash.
                    y[o] = Math.Tanh(sum);
                }
                double[] swap = x;
                x = y;
                y = swap;
            }
            for (int o = 0; o < Outputs; o++)
            {
                action[o] = (float)x[o];
            }
        }

        /// <summary>
        /// Reads an exported policy from <paramref name="json"/>; false with the reason in
        /// <paramref name="error"/> when the text is not one, or needs more than dense layers and tanh.
        /// </summary>
        public static bool TryParse(string json, out MlpPolicy policy, out string error)
        {
            policy = null;
            try
            {
                policy = Parse(json);
                error = null;
                return true;
            }
            catch (FormatException e)
            {
                error = e.Message;
                return false;
            }
        }

        // The file's shape for JsonUtility, which needs public fields named as the keys and no nested
        // arrays: weights are flat, row-major [in][out]. Keys read but unused here (ship_type, trained, ...) are skipped.
        [Serializable]
        private sealed class PolicyFile
        {
            public string format;
            public string activation;
            public string action_squash;
            public int[] layer_sizes;
            public LayerFile[] layers;
            public ObservationFile[] observation;
            public float decision_seconds;
        }

        [Serializable]
        private sealed class LayerFile
        {
            public int inputs;
            public int outputs;
            public float[] weights;
            public float[] biases;
        }

        [Serializable]
        private sealed class ObservationFile
        {
            public string name;
        }

        private static MlpPolicy Parse(string json)
        {
            PolicyFile file;
            try
            {
                file = JsonUtility.FromJson<PolicyFile>(json ?? string.Empty);
            }
            catch (ArgumentException e)
            {
                throw new FormatException($"the policy is not JSON: {e.Message}");
            }
            if (file == null)
            {
                throw new FormatException("the policy is not a JSON object");
            }
            Require("format", file.format, Format);
            Require("activation", file.activation, Tanh);
            Require("action_squash", file.action_squash, Tanh);

            int[] sizes = file.layer_sizes ?? new int[0];
            LayerFile[] layers = file.layers ?? new LayerFile[0];
            if (sizes.Length < 2 || layers.Length != sizes.Length - 1)
            {
                throw new FormatException($"{layers.Length} layers for {sizes.Length} layer sizes");
            }
            var weights = new float[layers.Length][];
            var biases = new float[layers.Length][];
            for (int l = 0; l < layers.Length; l++)
            {
                LayerFile layer = layers[l];
                if (layer == null || layer.inputs != sizes[l] || layer.outputs != sizes[l + 1])
                {
                    throw new FormatException($"layer {l} is not {sizes[l]} inputs by {sizes[l + 1]} outputs");
                }
                weights[l] = Vector(layer.weights, sizes[l] * sizes[l + 1], $"layer {l} weights");
                biases[l] = Vector(layer.biases, sizes[l + 1], $"layer {l} biases");
            }

            ObservationFile[] observed = file.observation ?? new ObservationFile[0];
            if (observed.Length != sizes[0])
            {
                throw new FormatException($"{observed.Length} observations for {sizes[0]} inputs");
            }
            var names = new string[observed.Length];
            for (int i = 0; i < names.Length; i++)
            {
                names[i] = observed[i]?.name;
            }
            if (file.decision_seconds <= 0f)
            {
                throw new FormatException("decision_seconds is not positive");
            }
            return new MlpPolicy(sizes, weights, biases, names, file.decision_seconds);
        }

        private static float[] Vector(float[] items, int count, string what)
        {
            int found = items?.Length ?? 0;
            if (found != count)
            {
                throw new FormatException($"{what} has {found} numbers, not {count}");
            }
            return items;
        }

        private static void Require(string key, string value, string expected)
        {
            if (value != expected)
            {
                throw new FormatException($"{key} is not {expected}, the only one read (dense layers and tanh)");
            }
        }
    }
}
