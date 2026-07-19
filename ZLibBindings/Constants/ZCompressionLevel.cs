namespace ZLibBindings.Constants;

public enum ZCompressionLevel
{
    Z_NO_COMPRESSION = 0,

    Z_BEST_SPEED = Level1,

    Level1 = 1,
    Level2 = 2,
    Level3 = 3,
    Level4 = 4,
    Level5 = 5,
    Level6 = 6,
    Level7 = 7,
    Level8 = 8,
    Level9 = 9,

    Z_BEST_COMPRESSION = 9,

    Z_DEFAULT_COMPRESSION = (-1),
}
