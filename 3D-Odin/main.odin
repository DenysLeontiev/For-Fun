package main

import "core:fmt"
import rnd "core:math/rand"
import rl "vendor:raylib"

TITLE :: "Odin | Game Of Life 3D"

SCREEN_WIDTH :: 800
SCREEN_HEIGHT :: 600

TARGET_FPS :: 15

CUBE_SIZE :: 1
CUBE_COLOR :: rl.RED

COLS :: 50
ROWS :: 50
DEPTH :: 50

grid_a: [COLS * ROWS * DEPTH]bool
grid_b: [COLS * ROWS * DEPTH]bool
grid := &grid_a
nextGrid := &grid_b

main :: proc() {

	rl.InitWindow(SCREEN_WIDTH, SCREEN_HEIGHT, TITLE)
	defer rl.CloseWindow()

	rl.SetTargetFPS(TARGET_FPS)

	cameraPos: rl.Vector3 = {75, 75, 75}
	cameraTarget: rl.Vector3 = {25, 25, 25}
	cameraUp: rl.Vector3 = {0, 1, 0}
	cameraFOV: f32 = 45.0
	cameraProjection := rl.CameraProjection.PERSPECTIVE

	camera: rl.Camera3D
	camera.position = cameraPos
	camera.target = cameraTarget
	camera.up = cameraUp
	camera.fovy = cameraFOV
	camera.projection = cameraProjection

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

		rl.BeginMode3D(camera)

		for z := 0; z < DEPTH; z += 1 {
			for y := 0; y < ROWS; y += 1 {
				for x := 0; x < COLS; x += 1 {
					if grid[idx(x, y, z)] {
						pos := rl.Vector3{f32(x), f32(y), f32(z)}
						size := rl.Vector3{CUBE_SIZE, CUBE_SIZE, CUBE_SIZE}
						rl.DrawCubeV(pos, size, rl.RED)
						rl.DrawCubeWiresV(pos, size, rl.MAROON)
					}
				}
			}
		}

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

		grid, nextGrid = nextGrid, grid

		rl.EndMode3D()
		rl.EndDrawing()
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
