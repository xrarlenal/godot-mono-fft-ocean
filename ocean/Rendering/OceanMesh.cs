using Godot;
using Godot.Collections;

namespace Ocean.Rendering;

/// <summary>
/// Generates flat XZ grid meshes for ocean clipmap rings.
/// The mesh is a regular grid in the XZ plane at y=0.
/// Wave displacement is applied in the vertex shader.
/// </summary>
public class OceanMesh
{
    /// <summary>
    /// Generate a flat XZ grid as an ArrayMesh.
    /// </summary>
    /// <param name="resolution">Number of vertices per side (e.g., 64 for 64×64 grid).</param>
    /// <param name="worldSize">Total world-space size of the grid in meters.</param>
    /// <returns>An ArrayMesh ready for use with MeshInstance3D.</returns>
    public static ArrayMesh GenerateGrid(int resolution, float worldSize)
    {
        int vertCount = resolution * resolution;
        var vertices = new Vector3[vertCount];
        var normals = new Vector3[vertCount];
        var tangents = new float[vertCount * 4]; // float[4] per tangent
        var uvs = new Vector2[vertCount];
        var indices = new int[(resolution - 1) * (resolution - 1) * 6];

        float halfSize = worldSize / 2.0f;
        float step = worldSize / (resolution - 1);

        // Generate vertices in XZ plane (Y = 0)
        for (int z = 0; z < resolution; z++)
        {
            for (int x = 0; x < resolution; x++)
            {
                int idx = z * resolution + x;

                float posX = -halfSize + x * step;
                float posZ = -halfSize + z * step;

                vertices[idx] = new Vector3(posX, 0.0f, posZ);
                normals[idx] = Vector3.Up; // Flat normal, will be overridden in shader
                uvs[idx] = new Vector2((float)x / (resolution - 1), (float)z / (resolution - 1));

                // Tangent (pointing along +X in world space)
                int tanIdx = idx * 4;
                tangents[tanIdx + 0] = 1.0f; // X
                tangents[tanIdx + 1] = 0.0f; // Y
                tangents[tanIdx + 2] = 0.0f; // Z
                tangents[tanIdx + 3] = 1.0f; // W (handedness)
            }
        }

        // Generate triangle indices
        int triIdx = 0;
        for (int z = 0; z < resolution - 1; z++)
        {
            for (int x = 0; x < resolution - 1; x++)
            {
                int topLeft = z * resolution + x;
                int topRight = topLeft + 1;
                int bottomLeft = (z + 1) * resolution + x;
                int bottomRight = bottomLeft + 1;

                // Triangle 1 (top-left, bottom-left, bottom-right)
                indices[triIdx++] = topLeft;
                indices[triIdx++] = bottomLeft;
                indices[triIdx++] = bottomRight;

                // Triangle 2 (top-left, bottom-right, top-right)
                indices[triIdx++] = topLeft;
                indices[triIdx++] = bottomRight;
                indices[triIdx++] = topRight;
            }
        }

        // Build ArrayMesh
        var arrays = new Array();
        arrays.Resize((int)Mesh.ArrayType.Max);

        arrays[(int)Mesh.ArrayType.Vertex] = vertices;
        arrays[(int)Mesh.ArrayType.Normal] = normals;
        arrays[(int)Mesh.ArrayType.Tangent] = tangents;
        arrays[(int)Mesh.ArrayType.TexUV] = uvs;
        arrays[(int)Mesh.ArrayType.Index] = indices;

        var arrayMesh = new ArrayMesh();
        arrayMesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);

        return arrayMesh;
    }

    /// <summary>
    /// Create a MeshInstance3D node with the generated ocean grid.
    /// </summary>
    public static MeshInstance3D CreateMeshInstance(int resolution, float worldSize, Material material)
    {
        var mesh = GenerateGrid(resolution, worldSize);

        var meshInstance = new MeshInstance3D
        {
            Mesh = mesh,
            MaterialOverride = material,
            Name = $"OceanRing_{resolution}x{resolution}"
        };

        return meshInstance;
    }
}
