; Сумма чисел 1..10. Результат 55 выводится через порт 2.
MOVI R0, 0
MOVI R1, 1
MOVI R2, 11
loop: ADD R0, R1
INC R1
CMP R1, R2
JN loop
OUT 2, R0
HALT
