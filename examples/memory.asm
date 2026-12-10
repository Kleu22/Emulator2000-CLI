; Запись в ОП и чтение из неё.
MOVI R0, 1234
STR R0, [100]
LDR R1, [100]
OUT 2, R1
HALT
