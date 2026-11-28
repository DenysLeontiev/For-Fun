package main

import "core:fmt"
import rnd "core:math/rand"
import rl "vendor:raylib"

TITLE :: "Odin | Game Of Life"

SCREEN_WIDTH :: 800
SCREEN_HEIGHT :: 600

CELL_SIZE :: 5

cols := 0
rows := 0

generation := 0
isPaused := false

grid: []bool // if true, cell is alive
nextGrid: []bool

main :: proc() {
	rl.SetConfigFlags({.WINDOW_RESIZABLE})
	rl.InitWindow(SCREEN_WIDTH, SCREEN_HEIGHT, TITLE)
	defer rl.CloseWindow()
	rl.SetWindowMinSize(200, 150)

	rl.ToggleBorderlessWindowed()

	rl.SetTargetFPS(15)

	resizeGrid(int(rl.GetScreenWidth()) / CELL_SIZE, int(rl.GetScreenHeight()) / CELL_SIZE)
	defer delete(grid)
	defer delete(nextGrid)

	for y := 0; y < rows; y += 1 {
		for x := 0; x < cols; x += 1 {
			grid[y * cols + x] = rnd.int31_max(10) == 0
		}
	}

	for !rl.WindowShouldClose() {
		defer free_all(context.temp_allocator)

		if rl.IsKeyPressed(.F11) {
			rl.ToggleBorderlessWindowed()
		}

		newCols := int(rl.GetScreenWidth()) / CELL_SIZE
		newRows := int(rl.GetScreenHeight()) / CELL_SIZE

		if !rl.IsWindowMinimized() && newCols > 0 && newRows > 0 && (newCols != cols || newRows != rows) {
			resizeGrid(newCols, newRows)
		}

		rl.BeginDrawing()
		rl.ClearBackground(rl.RAYWHITE)

		if rl.IsMouseButtonDown(.LEFT) {
			mousePos := rl.GetMousePosition()

			cx := cast(int)mousePos.x / CELL_SIZE
			cy := cast(int)mousePos.y / CELL_SIZE

			if validateCellPosition(cx, cy) {
				addCell(cx, cy)
			}
		}

		if rl.IsKeyPressed(.SPACE) {
			isPaused = !isPaused
		}

		for y := 0; y < rows; y += 1 {
			for x := 0; x < cols; x += 1 {
				if grid[y * cols + x] {
					rl.DrawRectangle(
						i32(x * CELL_SIZE),
						i32(y * CELL_SIZE),
						CELL_SIZE,
						CELL_SIZE,
						rl.BLACK,
					)
				}
			}
		}

		if !isPaused {
			for y := 0; y < rows; y += 1 {
				for x := 0; x < cols; x += 1 {
					neighborsCount := countNeighbors(x, y)
					hasLife := grid[y * cols + x]

					if !hasLife && neighborsCount == 3 { 	// new life is born
						nextGrid[y * cols + x] = true
					} else if hasLife && (neighborsCount < 2 || neighborsCount > 3) { 	// cell dies
						nextGrid[y * cols + x] = false
					} else {
						nextGrid[y * cols + x] = hasLife // leave as it is
					}
				}
			}

			grid, nextGrid = nextGrid, grid

			generation += 1
		}

		drawGenerationText(generation)

		if isPaused {
			rl.DrawText("PAUSED", 10, 10, 20, rl.RED)
		}

		rl.EndDrawing()
	}
}

validateCellPosition :: proc(x: int, y: int) -> bool {
	return x >= 0 && y >= 0 && x < cols && y < rows
}

addCell :: proc(x: int, y: int) {
	grid[y * cols + x] = true
}

removeCell :: proc(x: int, y: int) {
	grid[y * cols + x] = false
}

countNeighbors :: proc(x: int, y: int) -> (count: int) {
	for i := -1; i < 2; i += 1 {
		for j := -1; j < 2; j += 1 {
			col := (x + i + cols) % cols // like earth globe (from the left side comes right side)
			row := (y + j + rows) % rows

			isSelfChecking := (col == x && row == y)
			hasLife := grid[row * cols + col]

			if hasLife && !isSelfChecking {
				count += 1
			}
		}
	}

	return
}

resizeGrid :: proc(newCols: int, newRows: int) {
	newGrid := make([]bool, newCols * newRows)

	keepCols := min(cols, newCols)
	keepRows := min(rows, newRows)

	for y := 0; y < keepRows; y += 1 {
		for x := 0; x < keepCols; x += 1 {
			newGrid[y * newCols + x] = grid[y * cols + x]
		}
	}

	delete(grid)
	delete(nextGrid)

	grid = newGrid
	nextGrid = make([]bool, newCols * newRows)

	cols = newCols
	rows = newRows
}

drawGenerationText :: proc(generation: int) {
	text := fmt.ctprintf("Generation: %d", generation)

	fontSize :: 20
	margin :: 10
	padding :: 8

	textWidth := rl.MeasureText(text, fontSize)

	panel := rl.Rectangle {
		x      = f32(rl.GetScreenWidth() - textWidth - padding * 2 - margin),
		y      = margin,
		width  = f32(textWidth + padding * 2),
		height = fontSize + padding * 2,
	}

	rl.DrawRectangleRounded(panel, 0.3, 8, rl.Fade(rl.BLACK, 0.6))
	rl.DrawRectangleRoundedLines(panel, 0.3, 8, rl.Fade(rl.WHITE, 0.3))

	rl.DrawText(text, i32(panel.x) + padding, i32(panel.y) + padding, fontSize, rl.RAYWHITE)
}
