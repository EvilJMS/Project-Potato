using UnityEngine;
using UnityEditor;

public class RotarMesh : EditorWindow
{
    [MenuItem("Tools/Rotar Mesh Seleccionado")]
    static void Init()
    {
        MeshFilter mf = Selection.activeGameObject?.GetComponent<MeshFilter>();
        if (mf == null || mf.sharedMesh == null)
        {
            Debug.LogError("Selecciona en la escena un objeto que tenga un MeshFilter.");
            return;
        }

        // Clonar la malla para no romper el FBX original
        Mesh mesh = Instantiate(mf.sharedMesh);
        Vector3[] vertices = mesh.vertices;
        Vector3[] normals = mesh.normals;

        // Cambia estos grados si sigue apuntando mal (ej: 90, -90, 180 en X, Y o Z)
        Quaternion rotacion = Quaternion.Euler(-90f, 0f, 0f);

        for (int i = 0; i < vertices.Length; i++)
        {
            vertices[i] = rotacion * vertices[i];
            normals[i] = rotacion * normals[i];
        }

        mesh.vertices = vertices;
        mesh.normals = normals;
        mesh.RecalculateBounds();

        // Guardar la nueva malla corregida en Assets
        string ruta = "Assets/" + mf.sharedMesh.name + "_Corregido.asset";
        AssetDatabase.CreateAsset(mesh, ruta);
        AssetDatabase.SaveAssets();

        mf.sharedMesh = mesh;
        Debug.Log("Malla corregida y guardada en: " + ruta);
    }
}
