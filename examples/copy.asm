; Копируем текст с входной ленты на выходную перфоленту.
        MOVI R1, 0
read:   IN R0, 1
        CMP R0, R1
        JZ done
        OUT 3, R0
        JMP read
done:   HALT
