/// <summary>
/// The ten digits of the game's font, averaged from every digit in the W, T and M boxes of
/// the seven samples. Each is 12 x 18 cells of ink, 0 to f, stretched to the digit's own outline, so they
/// fit any panel size.
/// No W, T or M box in the samples holds a 3 or a 9. Those two come from the numbers in the colour-region
/// boxes (35, 63, 29: same font, same size) and from sample 4's stat values (1530.0, 13407.2, 13440.2,
/// 509.2%: same font, a little larger), one template for each size.
/// They were made with BoxReader.Glyphs, so a change to its clean-up means making them again.
/// </summary>
public static class DigitTemplates
{
    public const int Width = 12, Height = 18;

    public static int Count { get { return ink.Length; } }

    /// <summary>The digit a template stands for.</summary>
    public static int Digit(int template) { return digits[template]; }

    /// <summary>Ink 0..1, row by row.</summary>
    public static float[] Cells(int template) { return cells[template]; }

    /// <summary>The digit's width over its height, which the stretched cells no longer show.</summary>
    public static double Aspect(int template) { return aspect[template]; }

    static readonly int[] digits = { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 3, 9 };

    static readonly double[] aspect = { 0.798, 0.279, 0.592, 0.636, 0.622, 0.601, 0.762, 0.599, 0.700, 0.727, 0.521, 0.756 };

    static readonly string[] ink =
    {
        // 0
        "0027bccb8200" + "027ddaadd730" + "06ce9449ec60" + "3bea4003ae81" + "7dd400005da3" + "bfb200003cd7" +
        "ce9200003bfb" + "cd7100002afc" + "cc51000029fc" + "cc5100002afc" + "cd7100003bfc" + "ce9200003cfb" +
        "afb200003cd7" + "7dd510015da3" + "3aea5116be91" + "06cda67bec60" + "026acccdb620" + "00149bba6100",
        // 1
        "8abbbbbba997" + "7acdeeffeca8" + "3579bdeedb96" + "01259bddca85" + "00259bddca85" + "01259bddca85" +
        "01359bddca85" + "01359bddca85" + "01359bddca85" + "01359bddca85" + "01359bddca85" + "01359bddca85" +
        "01359bddca85" + "01359bddca85" + "01359bddca85" + "01369ceedb85" + "01369cdedb85" + "012478aa9864",
        // 2
        "259ccccb8510" + "59bbbaabc941" + "8a854337bc83" + "563100039dc8" + "110000027deb" + "000000038dfc" +
        "000000039eea" + "00000004beb6" + "00000027dd83" + "0000038ceb51" + "000026ceb620" + "00025adc6200" +
        "0026adc72000" + "126add830000" + "47befb500000" + "8dfffc754554" + "aefffecbbbb9" + "8aaaaabbbbb8",
        // 3 (larger)
        "6acccccb8410" + "bffdccefe951" + "ada7558ceea5" + "45321135afe9" + "000000006efc" + "000000007efb" +
        "01233346beb5" + "036888aded61" + "05bdddeffd50" + "049bbbabdd82" + "013333338ec6" + "000000007ef9" +
        "000000006efb" + "000000007efb" + "45432235afc6" + "adb977aded72" + "bffeeeffc620" + "7acccccb6100",
        // 4
        "0000027ba620" + "000016cfc620" + "00014aed8200" + "00027dd83000" + "0003ada42111" + "0038dd735874" +
        "016ceb439ec6" + "018dc623aea5" + "14bd9204ad82" + "49ed7104ad72" + "7dd94003ad72" + "9ec62114ad83" +
        "afda8889deb7" + "adddcdddefea" + "5778888adfd9" + "01111114beb5" + "00000003ae93" + "000000038a62",
        // 5
        "8bcccccccb95" + "bffdbaaaaa74" + "bfd853333321" + "bea410000000" + "bd8200000000" + "bc7100000000" +
        "bea644432100" + "bedcbbba8510" + "9cccccccc941" + "67544448cc83" + "221000039dc7" + "000000028dea" +
        "000000028efc" + "11100014aeea" + "55411138dd95" + "8b97679cc941" + "9ddcccdc8410" + "69bbbbb84100",
        // 6
        "000037aa6100" + "00137cdc7100" + "0138cca74000" + "026bc9411000" + "04ac84000000" + "28dd85433200" +
        "5bfecaaa9620" + "9dfeccccdb51" + "bffa6666bd93" + "cec611117dc7" + "cd9300005bea" + "ce8300004bfc" +
        "ceb400005cfc" + "aee710028ed8" + "5bea3136ce93" + "27aa768aca40" + "0248bcdd9410" + "00159bba5100",
        // 7
        "9cccccccccb8" + "8bbbbbbceffc" + "34444346bfea" + "00000003ada5" + "00000015bc61" + "00000139ec40" +
        "0000027cd930" + "000004aca520" + "000016cc7100" + "000138dc5000" + "00027bda4000" + "0004aec72000" +
        "0005cd931000" + "0027dc510000" + "026beb400000" + "04bed9300000" + "05ce94100000" + "049940000000",
        // 8
        "0149ccccb730" + "159cdbabcc83" + "38cc85449dc7" + "6cea30005cfb" + "7de710004aeb" + "6cd700005be9" +
        "39d943449db5" + "17ddbaabde82" + "17decccced60" + "5be95445ad71" + "9ed600006ca5" + "bfb400005bea" +
        "de9300004cfd" + "cea400016dfb" + "9ec610139ec6" + "5ac85469cb71" + "2479abcdb720" + "0016bccc7200",
        // 9 (larger)
        "0039cccc9200" + "149efddfe830" + "4aeea67aee81" + "9ee742247ec6" + "dfc300003cfa" + "dfc200002cfc" +
        "dfc200002cfd" + "bfd521125dfd" + "7ceb8557aefc" + "37cfdbbdefe9" + "026ceddeffb5" + "0026888bff92" +
        "00000139fd60" + "0000018dd620" + "000247ed8100" + "0014aee82000" + "0004ce830000" + "000289200000",
        // 3 (box size)
        "7aaaaaaa7310" + "addccccec842" + "9a85557adda5" + "542000259ed8" + "110000015cd9" + "000000003bd9" +
        "000000004bda" + "000000016cd8" + "123444469dc7" + "359bbbccdeb5" + "258abbbbcdb6" + "122333336cc7" +
        "000000003bd9" + "000000015cda" + "232100259ee9" + "6875557adda5" + "9ddcccded842" + "7abbbbbb8300",
        // 9 (box size)
        "00369aa96200" + "027bdccdb610" + "26bda77bdb40" + "5bec5115ce82" + "8ee92002aec7" + "afc610017dfa" +
        "bfb500006cfb" + "afc500006cfb" + "8ed821117dfb" + "5aec7777bee9" + "15ceccccefc7" + "0279999bee93" +
        "00122237cd61" + "00000049ca30" + "0001249cb620" + "00038bdc7300" + "0015cdb83100" + "0015a9631000",
    };

    static readonly float[][] cells = Decode();

    static float[][] Decode()
    {
        var all = new float[ink.Length][];
        for (int d = 0; d < ink.Length; d++)
        {
            all[d] = new float[Width * Height];
            for (int i = 0; i < all[d].Length; i++) all[d][i] = System.Convert.ToInt32(ink[d].Substring(i, 1), 16) / 15f;
        }
        return all;
    }
}
