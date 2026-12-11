using UnityEngine;

// Centers an orthographic camera on a board. Shared by the grid and GameMaster (GameMaster frames the camera
// for the selected level at start, so nothing in the world jumps when the board is built later).
public static class BoardCameraFraming
{
    public const float ExtraSize = 5f;

    public static void Frame(Camera camera, int width, int height, float cellSize)
    {
        if (camera == null)
            return;
        GetFraming(camera.aspect, width, height, cellSize, out Vector3 position, out float orthoSize);
        camera.transform.position = position;
        camera.orthographicSize = orthoSize;
    }

    public static void GetFraming(float aspect, int width, int height, float cellSize, out Vector3 position, out float orthoSize)
    {
        float gridWorldWidth = width * cellSize;
        float gridWorldHeight = height * cellSize;
        position = new Vector3(gridWorldWidth / 2f, gridWorldHeight / 2f, -10f);
        float sizeByHeight = gridWorldHeight / 2f + ExtraSize;
        float sizeByWidth = gridWorldWidth / (2f * aspect) + ExtraSize;
        orthoSize = Mathf.Max(sizeByHeight, sizeByWidth);
    }
}
