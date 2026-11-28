namespace Game.Gameplay.World
{
    using System.Collections.Generic;
    using UnityEngine;

    /// <summary>
    /// Builds an island's mesh from <see cref="WorldGenerator.IslandHeight"/>: a grid over the
    /// island's bounds, in the island's local space (its centre at the origin, the waterline at
    /// 0). Quads wholly in deep water are left out. One submesh: the island's material tells sand
    /// from grass by the height. UVs are world metres. The buffers are kept, so a build allocates nothing.
    /// </summary>
    public sealed class IslandMeshBuilder
    {
        /// <summary>Quads along a side, the same for every island.</summary>
        public const int Quads = 56;

        private const int Side = Quads + 1;
        private const float DeepShare = 0.5f; // a quad deeper than this share of the seabed all round is not drawn

        private readonly Vector3[] _vertices = new Vector3[Side * Side];
        private readonly Vector2[] _uvs = new Vector2[Side * Side];
        private readonly List<int> _triangles = new List<int>(Quads * Quads * 6);

        /// <summary>Fills <paramref name="mesh"/> with the island at <paramref name="site"/>.</summary>
        public void Build(WorldGenerator world, in IslandSite site, Mesh mesh)
        {
            Rect bounds = site.Bounds;
            float stepX = bounds.width / Quads;
            float stepZ = bounds.height / Quads;
            float deep = world.Settings.Seabed * DeepShare;

            for (int row = 0; row < Side; row++)
            {
                for (int column = 0; column < Side; column++)
                {
                    float x = bounds.xMin + column * stepX;
                    float z = bounds.yMin + row * stepZ;
                    float localX = x - site.Centre.x;
                    float localZ = z - site.Centre.y;
                    int i = row * Side + column;
                    _vertices[i] = new Vector3(localX, world.IslandHeight(site, x, z), localZ);
                    _uvs[i] = new Vector2(x, z);
                }
            }

            _triangles.Clear();
            for (int row = 0; row < Quads; row++)
            {
                for (int column = 0; column < Quads; column++)
                {
                    int a = row * Side + column;
                    int b = a + Side;
                    int c = a + 1;
                    int d = b + 1;
                    float ha = _vertices[a].y;
                    float hb = _vertices[b].y;
                    float hc = _vertices[c].y;
                    float hd = _vertices[d].y;
                    if (ha < deep && hb < deep && hc < deep && hd < deep)
                    {
                        continue;
                    }
                    _triangles.Add(a);
                    _triangles.Add(b);
                    _triangles.Add(c);
                    _triangles.Add(c);
                    _triangles.Add(b);
                    _triangles.Add(d);
                }
            }

            mesh.Clear();
            mesh.SetVertices(_vertices);
            mesh.SetUVs(0, _uvs);
            mesh.subMeshCount = 1;
            mesh.SetTriangles(_triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
        }
    }
}
