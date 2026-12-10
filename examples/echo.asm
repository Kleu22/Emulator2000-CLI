; Копирование входной ленты на терминал до нулевого символа.
loop: IN R0, 1
MOVI R1, 0
CMP R0, R1
JZ end
OUT 0, R0
JMP loop
end: HALT
