using UnityEngine;

public class GridManager : MonoBehaviour
{
    public int width = 9;
    public int height = 9;
    public float cellSize = 1f;

    void Start()
    {
        CreateGrid();
    }

    void CreateGrid()
    {
        for (int x = 0; x <= width; x++)
        {
            CreateLine(
                new Vector3(x * cellSize - 4.5f, 0.05f, 0),
                new Vector3(0.025f, 0.02f, height * cellSize)
            );
        }

        for (int z = 0; z <= height; z++)
        {
            CreateLine(
                new Vector3(0, 0.05f, z * cellSize - 4.5f),
                new Vector3(width * cellSize, 0.02f, 0.025f)
            );
        }
    }

    void CreateLine(Vector3 position, Vector3 scale)
    {
        GameObject line = GameObject.CreatePrimitive(PrimitiveType.Cube);

        line.name = "Grid Line";
        line.transform.SetParent(transform);

        line.transform.localPosition = position;
        line.transform.localScale = scale;

        line.GetComponent<Renderer>().material.color = Color.black;

        Destroy(line.GetComponent<Collider>());
    }
}
