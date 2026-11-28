// pure.c - Game of Life using only the Win32 API.
// No raylib, no C runtime (no malloc/printf/rand). Only system DLLs:
// kernel32, user32, gdi32 - they ship with every Windows install.
//
// Controls: left mouse = draw cells, Space = pause, Esc = quit.

#define WIN32_LEAN_AND_MEAN
#include <windows.h>

#define SCREEN_WIDTH 800
#define SCREEN_HEIGHT 600
#define MIN_WIDTH 200
#define MIN_HEIGHT 150
#define CELL_SIZE 5
#define TARGET_FPS 15

// Pixel colors in our back buffer are 0x00RRGGBB
#define PIXEL_BACKGROUND 0x00F5F5F5 // same as raylib's RAYWHITE
#define PIXEL_CELL 0x00000000       // black

// ---------------------------------------------------------------------------
// Game state
// ---------------------------------------------------------------------------

static int cols = 0;
static int rows = 0;

// The cell at column x, row y is grid[y * cols + x]
static unsigned char *grid = NULL;
static unsigned char *nextGrid = NULL;

static int generation = 0;
static int isPaused = 0;

static unsigned int randomState;

// ---------------------------------------------------------------------------
// Drawing state
// ---------------------------------------------------------------------------

static int screenWidth = 0;
static int screenHeight = 0;

static HDC backDC;              // off-screen canvas we draw on (avoids flicker)
static HBITMAP backBitmap;      // the canvas memory
static unsigned int *pixels;    // direct access to the canvas pixels
static HFONT font;
static HPEN panelOutlinePen;

#define WINDOWED_STYLE WS_OVERLAPPEDWINDOW

static int isFullscreen = 0;
static WINDOWPLACEMENT windowedPlacement;

// ---------------------------------------------------------------------------
// Without the C runtime, the compiler may still emit calls to memset
// (e.g. for "= {0}"), so we provide our own.
// ---------------------------------------------------------------------------

void *memset(void *destination, int value, size_t count)
{
    unsigned char *p = destination;
    while (count--)
        *p++ = (unsigned char)value;
    return destination;
}

void *memcpy(void *destination, const void *source, size_t count)
{
    unsigned char *d = destination;
    const unsigned char *s = source;
    while (count--)
        *d++ = *s++;
    return destination;
}

// Tiny random number generator (replaces rand/srand)
static unsigned int nextRandom(void)
{
    randomState = randomState * 1103515245u + 12345u;
    return randomState >> 16;
}

// ---------------------------------------------------------------------------
// Game logic (same as main.c)
// ---------------------------------------------------------------------------

static int validateCellPosition(int x, int y)
{
    return x >= 0 && y >= 0 && x < cols && y < rows;
}

static int countNeighbors(const unsigned char *cells, int x, int y)
{
    int count = 0;

    for (int i = -1; i < 2; i++)
    {
        for (int j = -1; j < 2; j++)
        {
            if (i == 0 && j == 0)
                continue; // don't count the cell itself

            int col = (x + i + cols) % cols; // wrap around like a globe
            int row = (y + j + rows) % rows;

            if (cells[row * cols + col])
                count++;
        }
    }

    return count;
}

static void resizeGrid(int newCols, int newRows)
{
    HANDLE heap = GetProcessHeap();
    unsigned char *newGrid = HeapAlloc(heap, HEAP_ZERO_MEMORY, newCols * newRows);

    if (grid != NULL)
    {
        int keepCols = cols < newCols ? cols : newCols;
        int keepRows = rows < newRows ? rows : newRows;

        for (int y = 0; y < keepRows; y++)
            for (int x = 0; x < keepCols; x++)
                newGrid[y * newCols + x] = grid[y * cols + x];

        HeapFree(heap, 0, grid);
        HeapFree(heap, 0, nextGrid);
    }

    grid = newGrid;
    nextGrid = HeapAlloc(heap, HEAP_ZERO_MEMORY, newCols * newRows);

    cols = newCols;
    rows = newRows;
}

static void stepSimulation(void)
{
    for (int y = 0; y < rows; y++)
    {
        for (int x = 0; x < cols; x++)
        {
            int neighborsCount = countNeighbors(grid, x, y);
            int hasLife = grid[y * cols + x];

            if (!hasLife && neighborsCount == 3) // new life is born
                nextGrid[y * cols + x] = 1;
            else if (hasLife && (neighborsCount < 2 || neighborsCount > 3)) // cell dies
                nextGrid[y * cols + x] = 0;
            else
                nextGrid[y * cols + x] = (unsigned char)hasLife; // leave as it is
        }
    }

    unsigned char *temp = grid;
    grid = nextGrid;
    nextGrid = temp;

    generation++;
}

static void addCellAtMouse(LPARAM lParam)
{
    // (short) keeps negative values when the mouse leaves the window
    int mouseX = (short)LOWORD(lParam);
    int mouseY = (short)HIWORD(lParam);

    int cx = mouseX / CELL_SIZE;
    int cy = mouseY / CELL_SIZE;

    if (mouseX >= 0 && mouseY >= 0 && validateCellPosition(cx, cy))
        grid[cy * cols + cx] = 1;
}

// ---------------------------------------------------------------------------
// Rendering
// ---------------------------------------------------------------------------

// Darkens a rounded rectangle to 40% brightness = black panel at 60% opacity
static void darkenRoundedRect(int left, int top, int width, int height, int radius)
{
    for (int y = 0; y < height; y++)
    {
        for (int x = 0; x < width; x++)
        {
            // Distance into a corner; 0 when we're not in a corner area
            int dx = x < radius ? radius - x : (x >= width - radius ? x - (width - radius - 1) : 0);
            int dy = y < radius ? radius - y : (y >= height - radius ? y - (height - radius - 1) : 0);

            if (dx * dx + dy * dy > radius * radius)
                continue; // outside the rounded corner

            int px = left + x;
            int py = top + y;
            if (px < 0 || py < 0 || px >= screenWidth || py >= screenHeight)
                continue;

            unsigned int *p = &pixels[py * screenWidth + px];
            unsigned int c = *p;
            unsigned int r = ((c >> 16) & 0xFF) * 2 / 5;
            unsigned int g = ((c >> 8) & 0xFF) * 2 / 5;
            unsigned int b = (c & 0xFF) * 2 / 5;
            *p = (r << 16) | (g << 8) | b;
        }
    }
}

static void drawGenerationText(void)
{
    char buffer[64];
    int length = wsprintfA(buffer, "Generation: %d", generation); // user32's sprintf

    int margin = 10;
    int padding = 8;
    int radius = 8;

    SIZE textSize;
    GetTextExtentPoint32A(backDC, buffer, length, &textSize);

    int width = textSize.cx + padding * 2;
    int height = textSize.cy + padding * 2;
    int left = screenWidth - width - margin;
    int top = margin;

    darkenRoundedRect(left, top, width, height, radius);

    // Thin outline
    HGDIOBJ oldPen = SelectObject(backDC, panelOutlinePen);
    HGDIOBJ oldBrush = SelectObject(backDC, GetStockObject(NULL_BRUSH));
    RoundRect(backDC, left, top, left + width, top + height, radius * 2, radius * 2);
    SelectObject(backDC, oldBrush);
    SelectObject(backDC, oldPen);

    SetTextColor(backDC, RGB(245, 245, 245));
    TextOutA(backDC, left + padding, top + padding, buffer, length);
}

static void render(void)
{
    GdiFlush(); // finish pending GDI work before touching pixels directly

    // Background + cells: each pixel looks up which cell it belongs to.
    int cellsWidth = cols * CELL_SIZE;

    for (int y = 0; y < screenHeight; y++)
    {
        unsigned int *pixelRow = pixels + y * screenWidth;

        if (y / CELL_SIZE >= rows)
        {
            for (int x = 0; x < screenWidth; x++)
                pixelRow[x] = PIXEL_BACKGROUND;
            continue;
        }

        const unsigned char *cellRow = grid + (y / CELL_SIZE) * cols;

        for (int x = 0; x < cellsWidth; x++)
            pixelRow[x] = cellRow[x / CELL_SIZE] ? PIXEL_CELL : PIXEL_BACKGROUND;
        for (int x = cellsWidth; x < screenWidth; x++)
            pixelRow[x] = PIXEL_BACKGROUND;
    }

    drawGenerationText();

    if (isPaused)
    {
        SetTextColor(backDC, RGB(230, 41, 55)); // raylib's RED
        TextOutA(backDC, 10, 10, "PAUSED", 6);
    }
}

// ---------------------------------------------------------------------------
// Window
// ---------------------------------------------------------------------------

static void onResize(int width, int height)
{
    if (width <= 0 || height <= 0)
        return;
    if (width == screenWidth && height == screenHeight && pixels != NULL)
        return;

    screenWidth = width;
    screenHeight = height;

    BITMAPINFO info = {0};
    info.bmiHeader.biSize = sizeof(info.bmiHeader);
    info.bmiHeader.biWidth = screenWidth;
    info.bmiHeader.biHeight = -screenHeight; // negative = row 0 is the top
    info.bmiHeader.biPlanes = 1;
    info.bmiHeader.biBitCount = 32;
    info.bmiHeader.biCompression = BI_RGB;

    HBITMAP newBitmap = CreateDIBSection(backDC, &info, DIB_RGB_COLORS, (void **)&pixels, NULL, 0);
    SelectObject(backDC, newBitmap);
    if (backBitmap)
        DeleteObject(backBitmap);
    backBitmap = newBitmap;

    int newCols = screenWidth / CELL_SIZE;
    int newRows = screenHeight / CELL_SIZE;

    if (newCols > 0 && newRows > 0 && (newCols != cols || newRows != rows))
        resizeGrid(newCols, newRows);
}

static void setFullscreen(HWND window, int fullscreen)
{
    if (fullscreen)
    {
        windowedPlacement.length = sizeof(windowedPlacement);
        GetWindowPlacement(window, &windowedPlacement);

        MONITORINFO monitor = {0};
        monitor.cbSize = sizeof(monitor);
        GetMonitorInfoA(MonitorFromWindow(window, MONITOR_DEFAULTTOPRIMARY), &monitor);

        SetWindowLongA(window, GWL_STYLE, WS_POPUP | WS_VISIBLE);
        SetWindowPos(window, HWND_TOP,
                     monitor.rcMonitor.left, monitor.rcMonitor.top,
                     monitor.rcMonitor.right - monitor.rcMonitor.left,
                     monitor.rcMonitor.bottom - monitor.rcMonitor.top,
                     SWP_NOOWNERZORDER | SWP_FRAMECHANGED);
    }
    else
    {
        SetWindowLongA(window, GWL_STYLE, WINDOWED_STYLE | WS_VISIBLE);
        SetWindowPlacement(window, &windowedPlacement);
        SetWindowPos(window, NULL, 0, 0, 0, 0,
                     SWP_NOMOVE | SWP_NOSIZE | SWP_NOZORDER | SWP_NOOWNERZORDER | SWP_FRAMECHANGED);
    }

    isFullscreen = fullscreen;
}

static LRESULT CALLBACK windowProc(HWND window, UINT message, WPARAM wParam, LPARAM lParam)
{
    switch (message)
    {
    case WM_TIMER: // fires TARGET_FPS times per second
        if (!isPaused)
            stepSimulation();
        InvalidateRect(window, NULL, FALSE); // ask for a repaint
        return 0;

    case WM_LBUTTONDOWN:
        SetCapture(window); // keep getting mouse events while dragging outside
        addCellAtMouse(lParam);
        InvalidateRect(window, NULL, FALSE);
        return 0;

    case WM_MOUSEMOVE:
        if (wParam & MK_LBUTTON)
        {
            addCellAtMouse(lParam);
            InvalidateRect(window, NULL, FALSE);
        }
        return 0;

    case WM_LBUTTONUP:
        ReleaseCapture();
        return 0;

    case WM_KEYDOWN:
        // Bit 30 of lParam is set for auto-repeat while the key is held,
        // so this works like raylib's IsKeyPressed
        if (wParam == VK_SPACE && !(lParam & (1 << 30)))
        {
            isPaused = !isPaused;
            InvalidateRect(window, NULL, FALSE);
        }
        else if (wParam == VK_F11 && !(lParam & (1 << 30)))
        {
            setFullscreen(window, !isFullscreen);
        }
        else if (wParam == VK_ESCAPE)
        {
            DestroyWindow(window); // raylib closes on Esc too
        }
        return 0;

    case WM_SIZE:
        onResize(LOWORD(lParam), HIWORD(lParam));
        InvalidateRect(window, NULL, FALSE);
        return 0;

    case WM_GETMINMAXINFO:
    {
        RECT rect = {0, 0, MIN_WIDTH, MIN_HEIGHT};
        AdjustWindowRect(&rect, WINDOWED_STYLE, FALSE);
        MINMAXINFO *info = (MINMAXINFO *)lParam;
        info->ptMinTrackSize.x = rect.right - rect.left;
        info->ptMinTrackSize.y = rect.bottom - rect.top;
        return 0;
    }

    case WM_ERASEBKGND:
        return 1; // we paint everything ourselves; skipping this avoids flicker

    case WM_PAINT:
    {
        PAINTSTRUCT ps;
        HDC windowDC = BeginPaint(window, &ps);
        render();
        BitBlt(windowDC, 0, 0, screenWidth, screenHeight, backDC, 0, 0, SRCCOPY);
        EndPaint(window, &ps);
        return 0;
    }

    case WM_DESTROY:
        PostQuitMessage(0);
        return 0;
    }

    return DefWindowProcA(window, message, wParam, lParam);
}

static void createDrawingTools(void)
{
    backDC = CreateCompatibleDC(NULL);

    font = CreateFontA(-20, 0, 0, 0, FW_SEMIBOLD, 0, 0, 0, DEFAULT_CHARSET,
                       OUT_DEFAULT_PRECIS, CLIP_DEFAULT_PRECIS, ANTIALIASED_QUALITY,
                       DEFAULT_PITCH, "Segoe UI");
    SelectObject(backDC, font);
    SetBkMode(backDC, TRANSPARENT);

    panelOutlinePen = CreatePen(PS_SOLID, 1, RGB(140, 140, 140));
}

// Entry point. Without the C runtime there is no main(); Windows calls this directly.
void WinMainCRTStartup(void)
{
    HINSTANCE instance = GetModuleHandleA(NULL);

    createDrawingTools();

    WNDCLASSA windowClass = {0};
    windowClass.lpfnWndProc = windowProc;
    windowClass.hInstance = instance;
    windowClass.hCursor = LoadCursorA(NULL, (LPCSTR)IDC_ARROW);
    windowClass.lpszClassName = "GameOfLife";
    RegisterClassA(&windowClass);

    // Window whose *inside* is exactly 800x600, like raylib
    DWORD style = WINDOWED_STYLE;
    RECT rect = {0, 0, SCREEN_WIDTH, SCREEN_HEIGHT};
    AdjustWindowRect(&rect, style, FALSE);
    int windowWidth = rect.right - rect.left;
    int windowHeight = rect.bottom - rect.top;

    // Center on screen
    int windowX = (GetSystemMetrics(SM_CXSCREEN) - windowWidth) / 2;
    int windowY = (GetSystemMetrics(SM_CYSCREEN) - windowHeight) / 2;

    HWND window = CreateWindowExA(0, "GameOfLife", "Game of Life", style,
                                  windowX, windowY, windowWidth, windowHeight,
                                  NULL, NULL, instance, NULL);

    setFullscreen(window, 1);
    ShowWindow(window, SW_SHOW);

    RECT client;
    GetClientRect(window, &client);
    onResize(client.right, client.bottom);

    // Random start (replaces srand(time(NULL)) + rand() % 10 == 0)
    randomState = GetTickCount();
    for (int i = 0; i < cols * rows; i++)
        grid[i] = (nextRandom() % 10 == 0);

    SetTimer(window, 1, 1000 / TARGET_FPS, NULL);

    // Main loop: Windows sends us messages (timer, mouse, keys, paint)
    MSG message;
    while (GetMessageA(&message, NULL, 0, 0) > 0)
    {
        TranslateMessage(&message);
        DispatchMessageA(&message);
    }

    DeleteObject(panelOutlinePen);
    DeleteObject(font);
    DeleteDC(backDC);
    DeleteObject(backBitmap);

    HeapFree(GetProcessHeap(), 0, grid);
    HeapFree(GetProcessHeap(), 0, nextGrid);

    ExitProcess(0);
}
