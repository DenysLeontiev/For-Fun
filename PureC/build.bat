gcc -O2 -Wall -nostdlib -ffreestanding -fno-builtin -fno-tree-loop-distribute-patterns -mwindows -e WinMainCRTStartup pure.c -o GameOfLife_pure.exe -lkernel32 -luser32 -lgdi32 -s
