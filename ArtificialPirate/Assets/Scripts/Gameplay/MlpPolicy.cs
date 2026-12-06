namespace Game.Gameplay
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// A captain trained in the simulator, as Tools/sim/sim/export.py writes it (format
    /// <c>mlp-policy-v1</c>): dense layers <c>y = x W + b</c>, tanh after each hidden layer and on the
    /// output, which is the action. Only dense layers and tanh are read (plans/22_rl_pirates Q11: a
    /// network that needs more goes through Unity's Inference Engine instead). <see cref="Act"/>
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

        private static MlpPolicy Parse(string json)
        {
            if (!(JsonReader.Parse(json ?? string.Empty) is Dictionary<string, object> root))
            {
                throw new FormatException("the policy is not a JSON object");
            }
            Require(root, "format", Format);
            Require(root, "activation", Tanh);
            Require(root, "action_squash", Tanh);

            List<object> sizeList = List(root, "layer_sizes");
            var sizes = new int[sizeList.Count];
            for (int i = 0; i < sizes.Length; i++)
            {
                sizes[i] = (int)Number(sizeList[i], "layer_sizes");
            }
            List<object> layers = List(root, "layers");
            if (sizes.Length < 2 || layers.Count != sizes.Length - 1)
            {
                throw new FormatException($"{layers.Count} layers for {sizes.Length} layer sizes");
            }
            var weights = new float[layers.Count][];
            var biases = new float[layers.Count][];
            for (int l = 0; l < layers.Count; l++)
            {
                if (!(layers[l] is Dictionary<string, object> layer))
                {
                    throw new FormatException($"layer {l} is not an object");
                }
                weights[l] = Matrix(List(layer, "weights"), sizes[l], sizes[l + 1], l);
                biases[l] = Vector(List(layer, "biases"), sizes[l + 1], $"layer {l} biases");
            }

            List<object> observed = List(root, "observation");
            if (observed.Count != sizes[0])
            {
                throw new FormatException($"{observed.Count} observations for {sizes[0]} inputs");
            }
            var names = new string[observed.Count];
            for (int i = 0; i < names.Length; i++)
            {
                names[i] = observed[i] is Dictionary<string, object> entry && entry.TryGetValue("name", out object name) ? name as string : null;
            }
            if (!root.TryGetValue("decision_seconds", out object decision))
            {
                throw new FormatException("no decision_seconds");
            }
            float decisionSeconds = (float)Number(decision, "decision_seconds");
            if (decisionSeconds <= 0f)
            {
                throw new FormatException("decision_seconds is not positive");
            }
            return new MlpPolicy(sizes, weights, biases, names, decisionSeconds);
        }

        /// <summary>A layer's weights, rows by input and columns by output, flattened row after row.</summary>
        private static float[] Matrix(List<object> rows, int inputs, int outputs, int layer)
        {
            if (rows.Count != inputs)
            {
                throw new FormatException($"layer {layer} has {rows.Count} rows of weights for {inputs} inputs");
            }
            var flat = new float[inputs * outputs];
            for (int i = 0; i < inputs; i++)
            {
                if (!(rows[i] is List<object> row))
                {
                    throw new FormatException($"layer {layer} weights row {i} is not an array");
                }
                float[] values = Vector(row, outputs, $"layer {layer} weights row {i}");
                System.Array.Copy(values, 0, flat, i * outputs, outputs);
            }
            return flat;
        }

        private static float[] Vector(List<object> items, int count, string what)
        {
            if (items.Count != count)
            {
                throw new FormatException($"{what} has {items.Count} numbers, not {count}");
            }
            var values = new float[count];
            for (int i = 0; i < count; i++)
            {
                values[i] = (float)Number(items[i], what);
            }
            return values;
        }

        private static List<object> List(Dictionary<string, object> parent, string key)
        {
            if (!parent.TryGetValue(key, out object value) || !(value is List<object> list))
            {
                throw new FormatException($"no array {key}");
            }
            return list;
        }

        private static double Number(object value, string what)
        {
            if (!(value is double number))
            {
                throw new FormatException($"{what} holds something other than a number");
            }
            return number;
        }

        private static void Require(Dictionary<string, object> root, string key, string expected)
        {
            if (!root.TryGetValue(key, out object value) || !(value is string text) || text != expected)
            {
                throw new FormatException($"{key} is not {expected}, the only one read (dense layers and tanh)");
            }
        }
    }
}
