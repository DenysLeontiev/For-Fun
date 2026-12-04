package main

import "core:fmt"
import rnd "core:math/rand"
import rl "vendor:raylib"

TITLE :: "Odin | Game Of Life 3D"

SCREEN_WIDTH :: 1920
SCREEN_HEIGHT :: 1080

TARGET_FPS :: 15

CUBE_SIZE :: 1
CUBE_COLOR :: rl.RED

COLS :: 50
ROWS :: 50
DEPTH :: 50

INITIAL_CAMERA_POSITION: rl.Vector3 : {75, 75, 75}
INITIAL_CAMERA_TARGET: rl.Vector3 : {25, 25, 25}
CAMERA_UP: rl.Vector3 : {0, 1, 0}
CAMERA_FOV :: 45.0
CAMERA_PROJECTION :: rl.CameraProjection.PERSPECTIVE

grid_a: [COLS * ROWS * DEPTH]bool
grid_b: [COLS * ROWS * DEPTH]bool
grid := &grid_a
nextGrid := &grid_b

generation := 0
isPaused := false

main :: proc() {

	rl.InitWindow(SCREEN_WIDTH, SCREEN_HEIGHT, TITLE)
	defer rl.CloseWindow()

	rl.SetTargetFPS(TARGET_FPS)

	fmt.println(rl.IsWindowFullscreen())

	camera: rl.Camera3D
	camera.position = INITIAL_CAMERA_POSITION
	camera.target = INITIAL_CAMERA_TARGET
	camera.up = CAMERA_UP
	camera.fovy = CAMERA_FOV
	camera.projection = CAMERA_PROJECTION

	// init
	for z := 0; z < DEPTH; z += 1 {
		for y := 0; y < ROWS; y += 1 {
			for x := 0; x < COLS; x += 1 {
				grid[idx(x, y, z)] = rnd.int31_max(10) == 0
			}
		}
	}

	for !rl.WindowShouldClose() {
		rl.UpdateCamera(&camera, rl.CameraMode.FREE)

		rl.BeginDrawing()
		rl.ClearBackground(rl.RAYWHITE)

		if rl.IsKeyPressed(.SPACE) {
			isPaused = !isPaused
		}


		rl.BeginMode3D(camera)

		rl.DisableCursor()


		drawBorders()

		drawCubes()

		if !isPaused {
			handleLifecycle()

			grid, nextGrid = nextGrid, grid

			generation += 1
		}

		drawGenerationText(generation)

		rl.EndMode3D()
		rl.EndDrawing()
	}
}

drawBorders :: proc() {
	startPos: rl.Vector3 = {0, 0, 0}
	rl.DrawCubeWires(
		startPos,
		(DEPTH) * CUBE_SIZE,
		(COLS) * CUBE_SIZE,
		(ROWS) * CUBE_SIZE,
		rl.BLACK,
	)
}

drawCubes :: proc() {
	for z := 0; z < DEPTH; z += 1 {
		for y := 0; y < ROWS; y += 1 {
			for x := 0; x < COLS; x += 1 {
				if grid[idx(x, y, z)] {
					pos := rl.Vector3 {
						(COLS / 2) - f32(x),
						(ROWS / 2) - f32(y),
						(DEPTH / 2) - f32(z),
					}
					size := rl.Vector3{CUBE_SIZE, CUBE_SIZE, CUBE_SIZE}
					rl.DrawCubeV(pos, size, rl.RED)
					rl.DrawCubeWiresV(pos, size, rl.MAROON)
				}
			}
		}
	}
}

handleLifecycle :: proc() {
	for z := 0; z < DEPTH; z += 1 {
		for y := 0; y < ROWS; y += 1 {
			for x := 0; x < COLS; x += 1 {
				neighborsCount := countNeighbors(x, y, z)
				i := idx(x, y, z)
				hasLife := grid[i]

				if !hasLife && neighborsCount == 5 {
					nextGrid[i] = true
				} else if hasLife && (neighborsCount < 4 || neighborsCount > 5) {
					nextGrid[i] = false
				} else {
					nextGrid[i] = hasLife
				}
			}
		}
	}
}

countNeighbors :: proc(x: int, y: int, z: int) -> (count: int) {
	for k := -1; k <= 1; k += 1 {
		for j := -1; j <= 1; j += 1 {
			for i := -1; i <= 1; i += 1 {
				if i == 0 && j == 0 && k == 0 do continue

				col := (x + i + COLS) % COLS
				row := (y + j + ROWS) % ROWS
				dep := (z + k + DEPTH) % DEPTH

				if grid[idx(col, row, dep)] {
					count += 1
				}
			}
		}
	}
	return
}

idx :: proc(x, y, z: int) -> int {
	return z * (COLS * ROWS) + y * COLS + x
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
