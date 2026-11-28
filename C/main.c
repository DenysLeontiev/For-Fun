#include "raylib.h"
#include <stdio.h>
#include <stdlib.h>
#include <time.h>

bool validateCellPosition(int x, int y);
void addCell(bool *grid, int x, int y);
void removeCell(bool *grid, int x, int y);

int countNeighbors(bool *grid, int x, int y);

void resizeGrid(int newCols, int newRows);

void drawGenerationText(int generation);

const char *title = "C | Game of Life";
const int SCREEN_WIDTH = 800;
const int SCREEN_HEIGHT = 600;

const int CELL_SIZE = 5;

int cols = 0;
int rows = 0;

// The cell at column x, row y is grid[y * cols + x]
bool *grid = NULL; // is true, cell is alive
bool *nextGrid = NULL;

int main(void)
{
    srand(time(NULL));

    int generation = 0;
    bool isPaused = false;

    SetConfigFlags(FLAG_WINDOW_RESIZABLE);
    InitWindow(SCREEN_WIDTH, SCREEN_HEIGHT, title);
    SetWindowMinSize(200, 150);

    ToggleBorderlessWindowed();

    SetTargetFPS(15);

    resizeGrid(GetScreenWidth() / CELL_SIZE, GetScreenHeight() / CELL_SIZE);

    for (int y = 0; y < rows; y++)
    {
        for (int x = 0; x < cols; x++)
        {
            grid[y * cols + x] = (rand() % 10 == 0);
        }
    }

    while (!WindowShouldClose())
    {
        if (IsKeyPressed(KEY_F11))
        {
            ToggleBorderlessWindowed();
        }

        int newCols = GetScreenWidth() / CELL_SIZE;
        int newRows = GetScreenHeight() / CELL_SIZE;

        if (!IsWindowMinimized() && newCols > 0 && newRows > 0 && (newCols != cols || newRows != rows))
        {
            resizeGrid(newCols, newRows);
        }

        BeginDrawing();

        ClearBackground(RAYWHITE);

        if (IsMouseButtonDown(MOUSE_BUTTON_LEFT))
        {
            Vector2 mousePos = GetMousePosition();

            int cx = (int)mousePos.x / CELL_SIZE;
            int cy = (int)mousePos.y / CELL_SIZE;

            if (validateCellPosition(cx, cy))
                addCell(grid, cx, cy);
        }

        if (IsKeyPressed(KEY_SPACE))
        {
            isPaused = !isPaused;
        }

        for (int y = 0; y < rows; y++)
        {
            for (int x = 0; x < cols; x++)
            {
                if (grid[y * cols + x])
                {
                    DrawRectangle(x * CELL_SIZE, y * CELL_SIZE, CELL_SIZE, CELL_SIZE, BLACK);
                }
            }
        }

        if (!isPaused)
        {
            for (int y = 0; y < rows; y++)
            {
                for (int x = 0; x < cols; x++)
                {
                    int neighborsCount = countNeighbors(grid, x, y);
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

            bool *temp = grid;
            grid = nextGrid;
            nextGrid = temp;

            generation++;
        }

        drawGenerationText(generation);

        if (isPaused)
        {
            DrawText("PAUSED", 10, 10, 20, RED);
        }

        EndDrawing();
    }

    free(grid);
    grid = NULL;

    free(nextGrid);
    nextGrid = NULL;

    CloseWindow();

    return 0;
}

bool validateCellPosition(int x, int y)
{
    return x >= 0 && y >= 0 && x < cols && y < rows;
}

int countNeighbors(bool *grid, int x, int y)
{
    int count = 0;

    for (int i = -1; i < 2; i++)
    {
        for (int j = -1; j < 2; j++)
        {
            int col = (x + i + cols) % cols; // like earth globe (from the left side comes right side)
            int row = (y + j + rows) % rows;

            bool isSelfChecking = (col == x && row == y);
            bool hasLife = grid[row * cols + col];

            if (hasLife == true && isSelfChecking == false)
            {
                count++;
            }
        }
    }

    return count;
}

void resizeGrid(int newCols, int newRows)
{
    bool *newGrid = calloc(newRows * newCols, sizeof(bool));

    if (grid != NULL)
    {
        int keepCols = cols < newCols ? cols : newCols;
        int keepRows = rows < newRows ? rows : newRows;

        for (int y = 0; y < keepRows; y++)
        {
            for (int x = 0; x < keepCols; x++)
            {
                newGrid[y * newCols + x] = grid[y * cols + x];
            }
        }
    }

    free(grid);
    free(nextGrid);

    grid = newGrid;
    nextGrid = calloc(newRows * newCols, sizeof(bool));

    cols = newCols;
    rows = newRows;
}

void addCell(bool *grid, int x, int y)
{
    grid[y * cols + x] = true;
}

void removeCell(bool *grid, int x, int y)
{
    grid[y * cols + x] = false;
}

void drawGenerationText(int generation)
{
    char buffer[64];
    snprintf(buffer, sizeof(buffer), "Generation: %d", generation);

    int fontSize = 20;
    int margin = 10;
    int padding = 8;

    int textWidth = MeasureText(buffer, fontSize);

    Rectangle panel = {
        GetScreenWidth() - textWidth - padding * 2 - margin,
        margin,
        textWidth + padding * 2,
        fontSize + padding * 2};

    DrawRectangleRounded(panel, 0.3f, 8, Fade(BLACK, 0.6f));
    DrawRectangleRoundedLines(panel, 0.3f, 8, Fade(WHITE, 0.3f));

    DrawText(buffer, panel.x + padding, panel.y + padding, fontSize, RAYWHITE);
}
