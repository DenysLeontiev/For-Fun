using System.Numerics;
using Raylib_cs;

const string TITLE = "C# | Game of Life";
const int SCREEN_WIDTH = 800;
const int SCREEN_HEIGHT = 600;

const int CELL_SIZE = 5;

int cols = 0;
int rows = 0;

// The cell at column x, row y is grid[y * cols + x]
bool[] grid = []; // true = cell is alive
bool[] nextGrid = [];

int generation = 0;
bool isPaused = false;

Raylib.SetConfigFlags(ConfigFlags.ResizableWindow);
Raylib.InitWindow(SCREEN_WIDTH, SCREEN_HEIGHT, TITLE);
Raylib.SetWindowMinSize(200, 150);

Raylib.ToggleBorderlessWindowed();

Raylib.SetTargetFPS(15);

ResizeGrid(Raylib.GetScreenWidth() / CELL_SIZE, Raylib.GetScreenHeight() / CELL_SIZE);

Random rnd = new();

for (int y = 0; y < rows; y++)
{
    for (int x = 0; x < cols; x++)
    {
        grid[y * cols + x] = rnd.Next(10) == 0;
    }
}

while (!Raylib.WindowShouldClose())
{
    if (Raylib.IsKeyPressed(KeyboardKey.F11))
    {
        Raylib.ToggleBorderlessWindowed();
    }

    int newCols = Raylib.GetScreenWidth() / CELL_SIZE;
    int newRows = Raylib.GetScreenHeight() / CELL_SIZE;

    if (!Raylib.IsWindowMinimized() && newCols > 0 && newRows > 0 && (newCols != cols || newRows != rows))
    {
        ResizeGrid(newCols, newRows);
    }

    Raylib.BeginDrawing();

    Raylib.ClearBackground(Color.RayWhite);

    if (Raylib.IsMouseButtonDown(MouseButton.Left))
    {
        Vector2 mousePosition = Raylib.GetMousePosition();

        int cx = (int)mousePosition.X / CELL_SIZE;
        int cy = (int)mousePosition.Y / CELL_SIZE;

        if (ValidateCellPosition(cx, cy))
            AddCell(grid, cx, cy);
    }

    if (Raylib.IsKeyPressed(KeyboardKey.Space))
    {
        isPaused = !isPaused;
    }

    for (int y = 0; y < rows; y++)
    {
        for (int x = 0; x < cols; x++)
        {
            if (grid[y * cols + x])
            {
                Raylib.DrawRectangle(x * CELL_SIZE, y * CELL_SIZE, CELL_SIZE, CELL_SIZE, Color.Black);
            }
        }
    }

    if (!isPaused)
    {
        for (int y = 0; y < rows; y++)
        {
            for (int x = 0; x < cols; x++)
            {
                int neighborsCount = CountNeighbors(grid, x, y);
                bool hasLife = grid[y * cols + x];

                if (!hasLife && neighborsCount == 3) // new life is born
                {
                    nextGrid[y * cols + x] = true;
                }
                else if (hasLife && (neighborsCount < 2 || neighborsCount > 3)) // cell dies
                {
                    nextGrid[y * cols + x] = false;
                }
                else
                {
                    nextGrid[y * cols + x] = hasLife; // leave as it is
                }
            }
        }

        (grid, nextGrid) = (nextGrid, grid);

        generation++;
    }

    DrawGenerationText(generation);

    if (isPaused)
    {
        Raylib.DrawText("PAUSED", 10, 10, 20, Color.Red);
    }

    Raylib.EndDrawing();
}

Raylib.CloseWindow();

bool ValidateCellPosition(int x, int y)
{
    return x >= 0 && y >= 0 && x < cols && y < rows;
}

int CountNeighbors(bool[] grid, int x, int y)
{
    int count = 0;

    for (int i = -1; i < 2; i++)
    {
        for (int j = -1; j < 2; j++)
        {
            int col = (x + i + cols) % cols; // like earth globe (from the left side comes right side)
            int row = (y + j + rows) % rows;

            bool isSelfChecking = col == x && row == y;
            bool hasLife = grid[row * cols + col];

            if (hasLife && !isSelfChecking)
            {
                count++;
            }
        }
    }

    return count;
}

void ResizeGrid(int newCols, int newRows)
{
    bool[] newGrid = new bool[newCols * newRows];

    int keepCols = Math.Min(cols, newCols);
    int keepRows = Math.Min(rows, newRows);

    for (int y = 0; y < keepRows; y++)
    {
        for (int x = 0; x < keepCols; x++)
        {
            newGrid[y * newCols + x] = grid[y * cols + x];
        }
    }

    grid = newGrid;
    nextGrid = new bool[newCols * newRows];

    cols = newCols;
    rows = newRows;
}

void AddCell(bool[] grid, int x, int y)
{
    grid[y * cols + x] = true;
}

void RemoveCell(bool[] grid, int x, int y)
{
    grid[y * cols + x] = false;
}

static void DrawGenerationText(int generation)
{
    string text = $"Generation: {generation}";

    int fontSize = 20;
    int margin = 10;
    int padding = 8;

    int textWidth = Raylib.MeasureText(text, fontSize);

    Rectangle panel = new(
        Raylib.GetScreenWidth() - textWidth - padding * 2 - margin,
        margin,
        textWidth + padding * 2,
        fontSize + padding * 2);

    Raylib.DrawRectangleRounded(panel, 0.3f, 8, Raylib.Fade(Color.Black, 0.6f));
    Raylib.DrawRectangleRoundedLines(panel, 0.3f, 8, Raylib.Fade(Color.White, 0.3f));

    Raylib.DrawText(text, (int)panel.X + padding, (int)panel.Y + padding, fontSize, Color.RayWhite);
}
