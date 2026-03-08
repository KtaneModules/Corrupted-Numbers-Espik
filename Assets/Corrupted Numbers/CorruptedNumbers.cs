using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using KModkit;

class NumberDisplay {
    public int Value { get; set; }
    public string Text { get; set; }
    public int ColorID { get; set; }
    public int FontID { get; set; }
    public int FontSize { get; set; }

    public bool UpsideDown { get; set; }
    public bool FlippedText { get; set; }
    public bool Strikethrough { get; set; }
    public bool AdjustPosition { get; set; }

    public bool DisplayObject { get; set; }
    public bool CycleText { get; set; }
    public bool CycleColors { get; set; }

    public NumberDisplay(int value, string text) {
        Value = value;
        Text = text;
        ColorID = 0;
        FontID = 0;
        FontSize = 120;

        UpsideDown = false;
        FlippedText = false;
        Strikethrough = false;
        AdjustPosition = false;

        DisplayObject = false;
        CycleText = false;
        CycleColors = false;
    }
}

public class CorruptedNumbers : MonoBehaviour {
    public KMAudio Audio;
    public KMBombInfo Bomb;
    public KMBombModule Module;

    public KMSelectable[] DirectionalButtons;
    public KMSelectable[] StageButtons;
    public MeshRenderer[] DisplayRenderers;
    public TextMesh[] DisplayTexts;
    public TextMesh StageCounter;

    public KMColorblindMode ColorblindMode;
    public GameObject ColorblindTextObject;
    public TextMesh[] ColorblindTexts;
    public Color[] TextColors;

    public Material[] FontMaterials;
    public Font[] TextFonts;
    public MeshRenderer[] StrikethroughRenderers;
    public TextMesh[] StrikethroughTexts;

    public GameObject[] StackingDigits;
    public GameObject[] WhitePixelPlanes;
    public GameObject[] ColorPixelPlanes;
    public GameObject[] StaticPlanes;

    public GameObject FullStaticPlane;
    public Renderer FullStaticRenderer;

    public Renderer[] StaticRenderers;
    public Texture2D[] StaticTextures;

    // Solving info
    private readonly string[] STAGE_BUTTON_LABELS = { "2", "3", "4", "5", "✔" };
    private readonly string[] COLOR_NAMES = { "white", "red", "green", "blue", "yellow", "magenta", "cyan", "orange" };
    private readonly char[] ALPHABET = { 'A', 'B', 'C', 'D', 'E', 'F', 'G', 'H', 'I', 'J', 'K', 'L', 'M', 'N', 'O', 'P', 'Q', 'R', 'S', 'T', 'U', 'V', 'W', 'X', 'Y', 'Z' };
    private readonly char[] ARROWS = { '←', '↑', '→', '↓' };
    private readonly string[] PORT_NAMES = { "DV\nI-D", "PAR\nALL\nEL", "PS\n/2", "RJ\n-45", "SER\nIAL", "STE\nREO\nRCA" };

    private readonly float[] DISPLAY_X_COORDS = { -0.2125f, 0.2875f };
    private readonly float TEXT_X_SHIFT = -0.0675f;

    private readonly float DISPLAY_Y_COORD = -0.03f;
    private readonly float TEXT_Y_SHIFT = 0.09f;

    private readonly int STATIC_FRAME_BUFFER = 6; // Updates every N frames, where N is the value

    private int[][] colorTable = new int[8][];
    private int[][] diagramTable = new int[8][];

    private Dictionary<char, int> letterValues = new Dictionary<char, int>();
    private Dictionary<int, int> fontToFontSize = new Dictionary<int, int>();
    private Dictionary<string, int> stringToFontSize = new Dictionary<string, int>();

    private List<string>[] charList = new List<string>[10];

    private int stage = 1;

    private NumberDisplay[] leftDisplays = new NumberDisplay[10];
    private NumberDisplay[] rightDisplays = new NumberDisplay[10];

    private int[] screenIndexes = new int[2];
    private int[] solutionValues = new int[2];

    private int[] colorIndexes = new int[2];
    private bool colorblind = false;

    private int diagramIndex = 0;
    private int[] buttonFunctions = new int[4];

    private int[] numberModifiers = new int[2];

    private int[] cycleIndex = new int[2];
    private int staticIndex = 0;
    private int staticCount = 0;

    // Logging info
    private static int moduleIdCounter = 1;
    private int moduleId;


    // Ran as bomb loads
    private void Awake() {
        moduleId = moduleIdCounter++;
        
        for (int i = 0; i < DirectionalButtons.Length; i++) {
            int j = i;
            DirectionalButtons[i].OnInteract += delegate () { DirectionalButtonPressed(j); return false; };
        }

        for (int i = 0; i < StageButtons.Length; i++) {
            int j = i;
            StageButtons[i].OnInteract += delegate () { StageButtonPressed(j); return false; };
        }
    }

    // Initializes module data
    private void Start() {
        // Sets the sizes for all the fonts
        fontToFontSize.Add(0, 120);
        fontToFontSize.Add(1, 72);
        fontToFontSize.Add(2, 78);
        fontToFontSize.Add(3, 84);
        fontToFontSize.Add(4, 54);
        fontToFontSize.Add(5, 72);

        // Initializes the displays
        for (int i = 0; i < leftDisplays.Length; i++)
            leftDisplays[i] = new NumberDisplay(i, i.ToString());

        for (int i = 0; i < rightDisplays.Length; i++)
            rightDisplays[i] = new NumberDisplay(i, i.ToString());

        for (int i = 0; i < buttonFunctions.Length; i++)
            buttonFunctions[i] = i;

        if (ColorblindMode.ColorblindModeActive) {
            colorblind = true;
            ColorblindTexts[0].text = COLOR_NAMES[0];
            ColorblindTexts[1].text = COLOR_NAMES[0];
        }

        // Assigns the letters to its alphabetic position
        for (int i = 0; i < ALPHABET.Length; i++)
            letterValues.Add(ALPHABET[i], i + 1);
        
        InitTables(); // Initializes the tables
        SetStringFontSizes(); // Sets the font sizes for stage 5

        CalculateStageOne();

        StartCoroutine(DisplayStatic(1.0f));
    }

    // Initializes the tables for stages 2-5
    private void InitTables() {
        colorTable[0] = new int[] { 0, 0, 0, 0, 0, 0 }; // White
        colorTable[1] = new int[] { 3, 2, 3, -1, -2, 0 }; // Red
        colorTable[2] = new int[] { 1, -3, 2, 2, -1, -2 }; // Green
        colorTable[3] = new int[] { -1, 3, -1, 1, -3, -3 }; // Blue
        colorTable[4] = new int[] { 2, -2, 3, 3, 3, 3 }; // Yellow
        colorTable[5] = new int[] { 0, 1, 0, -3, 0, -1 }; // Magenta
        colorTable[6] = new int[] { -2, 0, -3, 0, 1, 1 }; // Cyan
        colorTable[7] = new int[] { -3, -1, 1, -2, 2, 2 }; // Orange

        diagramTable[0] = new int[] { 0, 2, 1, 3 };
        diagramTable[1] = new int[] { 2, 3, 0, 1 };
        diagramTable[2] = new int[] { 3, 0, 2, 1 };
        diagramTable[3] = new int[] { 1, 0, 3, 2 };
        diagramTable[4] = new int[] { 2, 1, 0, 3 };
        diagramTable[5] = new int[] { 1, 3, 2, 0 };
        diagramTable[6] = new int[] { 3, 2, 1, 0 };
        diagramTable[7] = new int[] { 0, 1, 2, 3 };


        // Adds the applicable characters to represent each value in stage 5
        for (int i = 0; i < charList.Length; i++)
            charList[i] = new List<string>();

        charList[0].Add("-");
        charList[0].Add("∞");
        charList[0].Add("•");
        charList[0].Add("b"); // A random letter

        charList[1].Add("™");
        charList[1].Add("∆");
        charList[1].Add("¶");
        charList[1].Add("e"); // Any port name
        charList[1].Add("o"); // Any normal digit

        charList[2].Add("Ω");
        charList[2].Add("€");
        charList[2].Add("γ");
        charList[2].Add("?");

        charList[3].Add("≥");
        charList[3].Add("‰");
        charList[3].Add("ß");
        charList[3].Add("a"); // Static
        charList[3].Add("n"); // Rapidly cycling through 0-9 and A-Z

        charList[4].Add("≈");
        charList[4].Add("√");
        charList[4].Add("…");
        charList[4].Add("d"); // ← / ↑ / → / ↓

        charList[5].Add("£");
        charList[5].Add("»");
        charList[5].Add("ƒ");
        charList[5].Add("X");
        charList[5].Add("h"); // Random white pixels

        charList[6].Add("∑");
        charList[6].Add("¥");
        charList[6].Add("µ");
        charList[6].Add("c"); // A number in any other font besides Ostrich Sans Heavy
        charList[6].Add("f"); // Rapidly cycling through digits 0-9

        charList[7].Add("π");
        charList[7].Add("$");
        charList[7].Add("^");
        charList[7].Add("");
        charList[7].Add("j"); // All numbers stacked on top of each other

        charList[8].Add("∫");
        charList[8].Add("∏");
        charList[8].Add("α");
        charList[8].Add("*");

        charList[9].Add("≠");
        charList[9].Add("¡");
        charList[9].Add("ø");
        charList[9].Add("#");
        charList[9].Add("g"); // Rapidly cycling through random letters

        // Gets the offset for the multicolored options for stage 5
        var lastDigit = Bomb.GetSerialNumberNumbers().Last();
        var batteries = Math.Min(5, Bomb.GetBatteryCount());

        lastDigit = lastDigit >= colorTable.Length ? colorTable.Length - (lastDigit - colorTable.Length + 2) : lastDigit;
        var offset = colorTable[lastDigit][batteries];

        if (offset >= 0)
            charList[offset].Add("m"); // Any letter but rapidly changing color

        if (offset >= -2)
            charList[2 + offset].Add("i"); // Rapidly cycling through digits 0-9, and rapidly changing color

        charList[4 + offset].Add("l"); // Random multicolored pixels

        if (offset < 2)
            charList[8 + offset].Add("k"); // Any number but rapidly changing color
    }

    // Sets the font sizes for each display in stage 5
    private void SetStringFontSizes() {
        for (int i = 0; i < ALPHABET.Length; i++) // All letters
            stringToFontSize.Add(ALPHABET[i].ToString(), fontToFontSize[0]);

        for (int i = 0; i < 10; i++) // All numbers
            stringToFontSize.Add(i.ToString(), fontToFontSize[0]);

        // Characters that display properly in Ostrich Sans Heavy
        stringToFontSize.Add("€", fontToFontSize[0]);
        stringToFontSize.Add("ß", fontToFontSize[0]);
        stringToFontSize.Add("$", fontToFontSize[0]);
        stringToFontSize.Add("¡", fontToFontSize[0]);
        stringToFontSize.Add("ø", fontToFontSize[0]);
        stringToFontSize.Add("-", fontToFontSize[0]);
        stringToFontSize.Add("•", fontToFontSize[0]);
        stringToFontSize.Add("£", fontToFontSize[0]);
        stringToFontSize.Add("?", fontToFontSize[0]);
        stringToFontSize.Add("", fontToFontSize[0]);
        stringToFontSize.Add("*", fontToFontSize[0]);

        // Characters that are too big or don't display properly in Ostrich Sans Heavy
        stringToFontSize.Add("Ω", 60);
        stringToFontSize.Add("γ", 84);
        stringToFontSize.Add("≈", 78);
        stringToFontSize.Add("√", 72);
        stringToFontSize.Add("…", 48);
        stringToFontSize.Add("≥", 84);
        stringToFontSize.Add("‰", 42);
        stringToFontSize.Add("π", 60);
        stringToFontSize.Add("^", 90);
        stringToFontSize.Add("™", 72);
        stringToFontSize.Add("∆", 72);
        stringToFontSize.Add("¶", 72);
        stringToFontSize.Add("∫", 84);
        stringToFontSize.Add("∏", 60);
        stringToFontSize.Add("α", 78);
        stringToFontSize.Add("≠", 84);
        stringToFontSize.Add("∑", 60);
        stringToFontSize.Add("¥", 72);
        stringToFontSize.Add("µ", 90);
        stringToFontSize.Add("∞", 72);
        stringToFontSize.Add("»", 96);
        stringToFontSize.Add("ƒ", 78);
        stringToFontSize.Add("#", 90);

        // Arrows - keeping them a consistent size
        for (int i = 0; i < ARROWS.Length; i++)
            stringToFontSize.Add(ARROWS[i].ToString(), 42);

        // Port names
        stringToFontSize.Add(PORT_NAMES[0], 54); // DVI-D
        stringToFontSize.Add(PORT_NAMES[1], 36); // PARALLEL
        stringToFontSize.Add(PORT_NAMES[2], 60); // PS/2
        stringToFontSize.Add(PORT_NAMES[3], 42); // RJ-45
        stringToFontSize.Add(PORT_NAMES[4], 36); // SERIAL
        stringToFontSize.Add(PORT_NAMES[5], 36); // STEREO RCA
    }


    // Calculates stage 1
    private void CalculateStageOne() {
        // Generates the starting number
        var startNumber = UnityEngine.Random.Range(0, 100);
        var solutionNumber = 0;
        Debug.LogFormat("[Corrupted Numbers #{0}] The original number is {1}.", moduleId, startNumber.ToString("00"));

        screenIndexes[0] = startNumber / 10;
        screenIndexes[1] = startNumber % 10;

        UpdateDisplay(0);
        UpdateDisplay(1);

        // Gets the solution
        if (startNumber < 50) {
            solutionNumber = Bomb.GetSerialNumberNumbers().Last() * 10;
            solutionNumber += Bomb.GetBatteryCount() % 10;
        }

        else {
            solutionNumber = Bomb.GetSerialNumberNumbers().First() * 10;
            solutionNumber += Bomb.GetPortCount() % 10;
        }

        char[] letters = Bomb.GetSerialNumberLetters().ToArray();
        for (int i = 0; i < letters.Length; i++) {
            if (letters[i] == 'A' || letters[i] == 'E' || letters[i] == 'I' || letters[i] == 'O' || letters[i] == 'U')
                solutionNumber += letterValues[letters[i]];
        }

        if (Bomb.GetPortCount(Port.RJ45) > 0)
            solutionNumber *= 2;

        if (Bomb.GetPortCount(Port.StereoRCA) > 0)
            solutionNumber = (int) Math.Round(solutionNumber / 2.0);

        if (Bomb.IsIndicatorOn(Indicator.BOB))
            solutionNumber -= 43;

        else if (Bomb.IsIndicatorOff(Indicator.BOB))
            solutionNumber -= 86;

        while (solutionNumber < 0)
            solutionNumber += 25;

        solutionNumber %= 100;

        solutionValues[0] = solutionNumber / 10;
        solutionValues[1] = solutionNumber % 10;

        Debug.LogFormat("[Corrupted Numbers #{0}] The correct answer for stage 1 is {1}{2}.", moduleId,
            solutionValues[0], solutionValues[1]);
    }

    // Calculates stage 2
    private void CalculateStageTwo() {
        // Generates the colors
        for (int i = 0; i < DisplayTexts.Length; i++) {
            var color = UnityEngine.Random.Range(0, colorTable.Length);
            colorIndexes[i] = color;

            for (int j = 0; j < leftDisplays.Length; j++) {
                if (i == 0)
                    leftDisplays[j].ColorID = color;

                else
                    rightDisplays[j].ColorID = color;
            }
        }

        UpdateDisplay(0);
        UpdateDisplay(1);

        Debug.LogFormat("[Corrupted Numbers #{0}] The numbers are now colored {1} and {2}.",
            moduleId, COLOR_NAMES[colorIndexes[0]], COLOR_NAMES[colorIndexes[1]]);

        // Gets the solution
        var batteries = Math.Min(5, Bomb.GetBatteryCount());

        solutionValues[0] += colorTable[colorIndexes[0]][batteries];
        solutionValues[1] += colorTable[colorIndexes[1]][batteries];

        solutionValues[0] = FormatIndex(solutionValues[0]);
        solutionValues[1] = FormatIndex(solutionValues[1]);

        Debug.LogFormat("[Corrupted Numbers #{0}] The correct answer for stage 2 is {1}{2}.", moduleId,
            solutionValues[0], solutionValues[1]);
    }

    // Calculates stage 3
    private void CalculateStageThree() {
        // Removes the colors
        for (int i = 0; i < DisplayTexts.Length; i++) {
            colorIndexes[i] = 0;

            for (int j = 0; j < leftDisplays.Length; j++) {
                if (i == 0)
                    leftDisplays[j].ColorID = 0;

                else
                    rightDisplays[j].ColorID = 0;
            }
        }

        UpdateDisplay(0);
        UpdateDisplay(1);

        // Changes the button functions
        diagramIndex = UnityEngine.Random.Range(0, diagramTable.Length);

        for (int i = 0; i < buttonFunctions.Length; i++)
            buttonFunctions[i] = diagramTable[diagramIndex][i];

        Debug.LogFormat("[Corrupted Numbers #{0}] The buttons' functions now match diagram {1}.", moduleId, diagramIndex + 1);

        // Gets the solution
        switch (diagramIndex) {
            case 1:
                solutionValues[0] = Bomb.GetSerialNumberNumbers().First();
                solutionValues[1] = 4;
                break;

            case 2:
                solutionValues[0] = Bomb.GetBatteryHolderCount();
                solutionValues[1] = Bomb.GetPortCount();
                break;

            case 3:
                solutionValues[0] = 8;
                solutionValues[1] = Bomb.GetBatteryCount(Battery.AA);
                break;

            case 4:
                solutionValues[1] = Bomb.GetSerialNumberNumbers().Last();
                break;

            case 5:
                solutionValues[0] = letterValues[Bomb.GetSerialNumberLetters().First()];
                solutionValues[1] = Bomb.GetOffIndicators().Count();
                break;

            case 6:
                solutionValues[0] = Bomb.GetModuleNames().Count();
                solutionValues[1] = Bomb.GetPortPlateCount();
                break;

            case 7:
                solutionValues[0] = Bomb.GetIndicators().Count();
                solutionValues[1] = Bomb.GetBatteryCount();
                break;

            default:
                solutionValues[0] = Bomb.GetOnIndicators().Count();
                solutionValues[1] = Bomb.GetBatteryCount(Battery.D);
                break;
        }

        solutionValues[0] = FormatIndex(solutionValues[0]);
        solutionValues[1] = FormatIndex(solutionValues[1]);

        Debug.LogFormat("[Corrupted Numbers #{0}] The correct answer for stage 3 is {1}{2}.", moduleId,
            solutionValues[0], solutionValues[1]);
    }

    // Calculates stage 4
    private void CalculateStageFour() {
        // Fixes the buttons
        for (int i = 0; i < buttonFunctions.Length; i++)
            buttonFunctions[i] = i;

        // Changes the number displays
        numberModifiers[0] = 0;
        numberModifiers[1] = 0;

        for (int i = 0; i < DisplayTexts.Length; i++) {
            var rand = UnityEngine.Random.Range(0, 2);

            if (rand == 1) { // Mirrors text
                if (i == 0) {
                    numberModifiers[i] += 1;

                    for (int j = 0; j < leftDisplays.Length; j++) {
                        leftDisplays[j].FlippedText = true;
                        leftDisplays[j].AdjustPosition = !leftDisplays[j].AdjustPosition;
                    }
                }

                else {
                    numberModifiers[i] += 4;

                    for (int j = 0; j < rightDisplays.Length; j++) {
                        rightDisplays[j].FlippedText = true;
                        rightDisplays[j].AdjustPosition = !rightDisplays[j].AdjustPosition;
                    }
                }
            }

            rand = UnityEngine.Random.Range(0, 2);

            if (rand == 1) {  // Adds strikethrough texts
                if (i == 0) {
                    numberModifiers[i] += 2;

                    for (int j = 0; j < leftDisplays.Length; j++)
                        leftDisplays[j].Strikethrough = true;
                }

                else {
                    numberModifiers[i] += 1;

                    for (int j = 0; j < rightDisplays.Length; j++)
                        rightDisplays[j].Strikethrough = true;
                }
                    
            }

            rand = UnityEngine.Random.Range(0, 2);

            if (rand == 1) {  // Pixelates text
                if (i == 0) {
                    numberModifiers[i] += 4;

                    for (int j = 0; j < leftDisplays.Length; j++) {
                        leftDisplays[j].FontID = 1;
                        leftDisplays[j].FontSize = fontToFontSize[1];
                    }
                }


                else {
                    numberModifiers[i] += 8;

                    for (int j = 0; j < rightDisplays.Length; j++) {
                        rightDisplays[j].FontID = 1;
                        rightDisplays[j].FontSize = fontToFontSize[1];
                    }
                }
                    
            }

            rand = UnityEngine.Random.Range(0, 2);

            if (rand == 1) {  // Flips text upside-down
                if (i == 0) {
                    numberModifiers[i] += 8;

                    for (int j = 0; j < leftDisplays.Length; j++) {
                        leftDisplays[j].UpsideDown = true;
                        leftDisplays[j].AdjustPosition = !leftDisplays[j].AdjustPosition;
                    }
                }


                else {
                    numberModifiers[i] += 2;

                    for (int j = 0; j < rightDisplays.Length; j++) {
                        rightDisplays[j].UpsideDown = true;
                        rightDisplays[j].AdjustPosition = !rightDisplays[j].AdjustPosition;
                    }
                }  
            }
        }

        UpdateDisplay(0);
        UpdateDisplay(1);

        Debug.LogFormat("[Corrupted Numbers #{0}] The left number {1}.", moduleId, FormatTransformations(0, numberModifiers[0]));
        Debug.LogFormat("[Corrupted Numbers #{0}] The right number {1}.", moduleId, FormatTransformations(1, numberModifiers[1]));

        // Gets the solution
        switch (numberModifiers[0]) {
            case 1: solutionValues[0] = 9; break;
            case 2: solutionValues[0] = 4; break;
            case 3: solutionValues[0] = 3; break;
            case 4: solutionValues[0] = 7; break;
            case 5: solutionValues[0] = 6; break;
            case 6: solutionValues[0] = 8; break;
            case 7: solutionValues[0] = 5; break;
            case 8: solutionValues[0] = 0; break;
            case 9: solutionValues[0] = 8; break;
            case 10: solutionValues[0] = 6; break;
            case 11: solutionValues[0] = 2; break;
            case 12: solutionValues[0] = 1; break;
            case 13: solutionValues[0] = 9; break;
            case 14: solutionValues[0] = 6; break;
            case 15: solutionValues[0] = 9; break;
            default: solutionValues[0] = 2; break;
        }

        switch (numberModifiers[1]) {
            case 1: solutionValues[1] = 4; break;
            case 2: solutionValues[1] = 7; break;
            case 3: solutionValues[1] = 9; break;
            case 4: solutionValues[1] = 5; break;
            case 5: solutionValues[1] = 1; break;
            case 6: solutionValues[1] = 5; break;
            case 7: solutionValues[1] = 3; break;
            case 8: solutionValues[1] = 6; break;
            case 9: solutionValues[1] = 8; break;
            case 10: solutionValues[1] = 2; break;
            case 11: solutionValues[1] = 6; break;
            case 12: solutionValues[1] = 7; break;
            case 13: solutionValues[1] = 1; break;
            case 14: solutionValues[1] = 8; break;
            case 15: solutionValues[1] = 5; break;
            default: solutionValues[1] = 0; break;
        }

        Debug.LogFormat("[Corrupted Numbers #{0}] The correct answer for stage 4 is {1}{2}.", moduleId,
            solutionValues[0], solutionValues[1]);
    }

    // Calculates stage 5
    private void CalculateStageFive() {
        // Randomizes the values of the text slots
        int[] values = { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9 };

        for (int i = 0; i < leftDisplays.Length; i++) {
            var rand = UnityEngine.Random.Range(0, leftDisplays.Length - i);
            leftDisplays[i].Value = values[rand];

            for (int j = rand; j < leftDisplays.Length - i - 1; j++)
                values[j] = values[j + 1];
        }

        values = new int[] { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9 };

        for (int i = 0; i < rightDisplays.Length; i++) {
            var rand = UnityEngine.Random.Range(0, rightDisplays.Length - i);
            rightDisplays[i].Value = values[rand];

            for (int j = rand; j < rightDisplays.Length - i - 1; j++)
                values[j] = values[j + 1];
        }

        // Chooses characters to represent the values
        for (int i = 0; i < leftDisplays.Length; i++) {
            var value = leftDisplays[i].Value;
            var toAdd = charList[value].PickRandom();
            leftDisplays[i] = FormatDisplay(value, toAdd);
        }

        for (int i = 0; i < rightDisplays.Length; i++) {
            var value = rightDisplays[i].Value;
            var toAdd = charList[value].PickRandom();
            rightDisplays[i] = FormatDisplay(value, toAdd);
        }

        UpdateDisplay(0);
        UpdateDisplay(1);

        // Changes the button functions (again)
        diagramIndex = UnityEngine.Random.Range(0, diagramTable.Length);

        for (int i = 0; i < buttonFunctions.Length; i++)
            buttonFunctions[i] = diagramTable[diagramIndex][i];

        Debug.LogFormat("[Corrupted Numbers #{0}] The buttons' functions now match diagram {1}.", moduleId, diagramIndex + 1);

        // Gets the solution
        var solutionNumber = 0;
        var valueToAdd = 0;
        int[] intermediateIndexes = { screenIndexes[0], screenIndexes[1] };
        string[] buttonOrder = { "top-left", "top-right", "bottom-left", "bottom-right" };

        solutionNumber = leftDisplays[intermediateIndexes[0]].Value * 10 + rightDisplays[intermediateIndexes[1]].Value;
        Debug.LogFormat("[Corrupted Numbers #{0}] The current displayed number is {1}.", moduleId, solutionNumber.ToString("00"));

        for (int i = 0; i < buttonFunctions.Length; i++) {
            switch (buttonFunctions[i]) {
                case 1: // Right digit +1
                    intermediateIndexes[1]++;
                    intermediateIndexes[1] = FormatIndex(intermediateIndexes[1]);
                    break;

                case 2: // Left digit -1
                    intermediateIndexes[0]--;
                    intermediateIndexes[0] = FormatIndex(intermediateIndexes[0]);
                    break;

                case 3: // Right digit -1
                    intermediateIndexes[1]--;
                    intermediateIndexes[1] = FormatIndex(intermediateIndexes[1]);
                    break;

                default: // Left digit +1
                    intermediateIndexes[0]++;
                    intermediateIndexes[0] = FormatIndex(intermediateIndexes[0]);
                    break;
            }

            valueToAdd = leftDisplays[intermediateIndexes[0]].Value * 10 + rightDisplays[intermediateIndexes[1]].Value;
            Debug.LogFormat("[Corrupted Numbers #{0}] Pressing the {1} button changes the displayed number to {2}.", moduleId, buttonOrder[i], valueToAdd.ToString("00"));

            solutionNumber += valueToAdd;
        }

        solutionNumber *= (diagramIndex + 1);
        solutionNumber %= 84;

        solutionValues[0] = solutionNumber / 10;
        solutionValues[1] = solutionNumber % 10;

        Debug.LogFormat("[Corrupted Numbers #{0}] The correct answer for stage 5 is {1}{2}.", moduleId,
            solutionValues[0], solutionValues[1]);
    }


    // Directional button pressed
    private void DirectionalButtonPressed(int i) {
        Audio.PlayGameSoundAtTransform(KMSoundOverride.SoundEffect.ButtonPress, transform);
        DirectionalButtons[i].AddInteractionPunch(0.5f);

        if (stage == 5) {
            Audio.PlaySoundAtTransform("brokenButtons_Correct", transform);
            StartCoroutine(DisplayStatic(0.1f));
        }

        switch (buttonFunctions[i]) {
            case 1: // Top-right -> Right digit +1
                screenIndexes[1]++;
                screenIndexes[1] = FormatIndex(screenIndexes[1]);
                UpdateDisplay(1);

                if (stage == 5)
                    StageCounter.text = "∧";

                break;

            case 2: // Bottom-left -> Left digit -1
                screenIndexes[0]--;
                screenIndexes[0] = FormatIndex(screenIndexes[0]);
                UpdateDisplay(0);

                if (stage == 5)
                    StageCounter.text = "∨";

                break;

            case 3: // Bottom-right -> Right digit -1
                screenIndexes[1]--;
                screenIndexes[1] = FormatIndex(screenIndexes[1]);
                UpdateDisplay(1);

                if (stage == 5)
                    StageCounter.text = "∨";

                break;

            default: // Top-left -> Left digit +1
                screenIndexes[0]++;
                screenIndexes[0] = FormatIndex(screenIndexes[0]);
                UpdateDisplay(0);

                if (stage == 5)
                    StageCounter.text = "∧";

                break;
        }
    }

    // Stage button pressed
    private void StageButtonPressed(int i) {
        Audio.PlayGameSoundAtTransform(KMSoundOverride.SoundEffect.ButtonPress, transform);

        if (i != stage - 1) { // Incorrect stage
            StageButtons[i].AddInteractionPunch();

            Debug.LogFormat("[Corrupted Numbers #{0}] You pressed the {1} button while it was stage {2}. Strike!", moduleId, STAGE_BUTTON_LABELS[i], stage);
            GetComponent<KMBombModule>().HandleStrike();

            if (stage == 5)
                StartCoroutine(DisplayStatic(0.25f));
        }

        else if (leftDisplays[screenIndexes[0]].Value != solutionValues[0] || rightDisplays[screenIndexes[1]].Value != solutionValues[1]) { // Incorrect number
            StageButtons[i].AddInteractionPunch();

            Debug.LogFormat("[Corrupted Numbers #{0}] You submitted {1}{2}. That was wrong. Strike!",
                moduleId, leftDisplays[screenIndexes[0]].Value, rightDisplays[screenIndexes[1]].Value);

            GetComponent<KMBombModule>().HandleStrike();

            if (stage == 5)
                StartCoroutine(DisplayStatic(0.25f));
        }

        else { // Correct
            Debug.LogFormat("[Corrupted Numbers #{0}] You submitted {1}{2}. That was correct!",
                moduleId, leftDisplays[screenIndexes[0]].Value, rightDisplays[screenIndexes[1]].Value);

            StageCounter.text = STAGE_BUTTON_LABELS[stage - 1];
            stage++;

            if (stage < 6) {
                StageButtons[i].AddInteractionPunch(1.0f + 0.1f * stage);
                Audio.PlaySoundAtTransform("brokenButtons_Correct", transform);
                Debug.LogFormat("[Corrupted Numbers #{0}] Moving on to stage {1}...", moduleId, stage);
                StartCoroutine(DisplayStatic(0.1f * (stage - 1)));
            }

            else
                StageButtons[i].AddInteractionPunch(4.0f);

            switch (stage) {
                case 2: CalculateStageTwo(); break;
                case 3: CalculateStageThree(); break;
                case 4: CalculateStageFour(); break;
                case 5: CalculateStageFive(); break;
                case 6: SolveModule(); break;
            }
        }
    }

    // Solve sequence
    private void SolveModule() {
        Audio.PlaySoundAtTransform("brokenButtons_Solve", transform);
        Debug.LogFormat("[Corrupted Numbers #{0}] All stages complete! Module solved!", moduleId);
        GetComponent<KMBombModule>().HandlePass();

        for (int i = 0; i < leftDisplays.Length; i++) {
            leftDisplays[i].Text = "";
            leftDisplays[i].CycleColors = false;
            leftDisplays[i].CycleText = false;
            leftDisplays[i].DisplayObject = false;
        }

        for (int i = 0; i < rightDisplays.Length; i++) {
            rightDisplays[i].Text = "";
            rightDisplays[i].CycleColors = false;
            rightDisplays[i].CycleText = false;
            rightDisplays[i].DisplayObject = false;
        }

        ColorblindTextObject.SetActive(false);
        UpdateDisplay(0);
        UpdateDisplay(1);

        StartCoroutine(DisplayStatic(1.0f));
    }


    // Updates the display on the module
    private void UpdateDisplay(int side) {
        var newDisplay = side == 1 ? rightDisplays[screenIndexes[side]] : leftDisplays[screenIndexes[side]];
        cycleIndex[side] = newDisplay.Value;

        var text = newDisplay.Text;
        var color = newDisplay.ColorID;
        var font = newDisplay.FontID;

        var scale = newDisplay.FlippedText ? -0.2f : 0.2f;
        var rotation = newDisplay.UpsideDown ? 180.0f : 0.0f;
        var textShift = newDisplay.AdjustPosition ? TEXT_X_SHIFT : 0;

        var strikethroughTextShift = font == 1 ? TEXT_Y_SHIFT : 0;

        DisplayTexts[side].text = newDisplay.DisplayObject ? "" : text;
        DisplayTexts[side].color = TextColors[color];

        DisplayTexts[side].font = TextFonts[font];
        DisplayRenderers[side].material = FontMaterials[font];
        DisplayTexts[side].fontSize = newDisplay.FontSize;

        DisplayTexts[side].transform.localScale = new Vector3(scale, 0.2f, 0.1f);
        DisplayTexts[side].transform.localEulerAngles = new Vector3(90.0f, rotation, 0.0f);
        DisplayTexts[side].transform.localPosition = new Vector3(DISPLAY_X_COORDS[side] + textShift, 0.51f, 0.0f);

        StrikethroughTexts[side].text = newDisplay.Strikethrough ? "-" : "";
        StrikethroughTexts[side].font = TextFonts[font];
        StrikethroughRenderers[side].material = FontMaterials[font];
        StrikethroughTexts[side].fontSize = fontToFontSize[font];

        StrikethroughTexts[side].transform.localPosition = new Vector3(DISPLAY_X_COORDS[side], 0.51f, DISPLAY_Y_COORD + strikethroughTextShift);

        if (colorblind)
            ColorblindTexts[side].text = COLOR_NAMES[color];

        if (newDisplay.CycleText || newDisplay.CycleColors)
            StartCoroutine(CycleDisplay(side, newDisplay.Value, newDisplay.Text, newDisplay.CycleText, newDisplay.CycleColors));

        StackingDigits[side].SetActive(false);
        WhitePixelPlanes[side].SetActive(false);
        ColorPixelPlanes[side].SetActive(false);
        StaticPlanes[side].SetActive(false);

        if (newDisplay.DisplayObject) {
            switch (text) {
                case "a": // Static
                    StaticPlanes[side].SetActive(true);
                    break;

                case "h": // Random white pixels
                    WhitePixelPlanes[side].SetActive(true);
                    break;

                case "j": // All numbers stacked on top of each other
                    StackingDigits[side].SetActive(true);
                    break;

                case "l": //  Random multicolored pixels
                    ColorPixelPlanes[side].SetActive(true);

                    if (colorblind)
                        ColorblindTexts[side].text = "multicolored";
                    break;
            }
        }
    }

    // Rapidly changes displays for stage 5
    private IEnumerator CycleDisplay(int side, int currentIndex, string code, bool cycleText, bool cycleColor) {
        var currentText = code;
        var currentCharIndex = 0;
        var currentColor = 0;

        while (cycleIndex[side] == currentIndex && stage != 6) {
            if (cycleColor) {
                var newColor = 0;
                do {
                    newColor = UnityEngine.Random.Range(0, TextColors.Length);
                } while (newColor == currentColor);

                DisplayTexts[side].color = TextColors[newColor];
                currentColor = newColor;

                if (colorblind)
                    ColorblindTexts[side].text = COLOR_NAMES[newColor];
            }

            if (cycleText) {
                var newText = "";
                switch (code) {
                    case "f": // Rapidly cycling through digits 0-9
                    case "i": // Rapidly cycling through digits 0-9, and rapidly changing color
                        newText = currentCharIndex.ToString();
                        DisplayTexts[side].text = newText;

                        currentCharIndex++;
                        currentCharIndex %= 10;
                        break;

                    case "g": // Rapidly cycling through random letters
                        do {
                            newText = ALPHABET[UnityEngine.Random.Range(0, ALPHABET.Length)].ToString();
                        } while (newText == currentText);

                        DisplayTexts[side].text = newText;
                        currentText = newText;
                        break;

                    case "n": // Rapidly cycling through 0-9 and A-Z
                        if (currentCharIndex < 10)
                            newText = currentCharIndex.ToString();

                        else
                            newText = ALPHABET[currentCharIndex - 10].ToString();

                        DisplayTexts[side].text = newText;

                        currentCharIndex++;
                        currentCharIndex %= 36;
                        break;
                }
            }

            yield return new WaitForSeconds(0.1f);
        }
    }

    // Formats the display properly for stage 5
    private NumberDisplay FormatDisplay(int value, string toAdd) {
        var newDisplay = new NumberDisplay(value, toAdd);
        var rand = 0;

        // Sets properties for the special characters
        switch (toAdd) {
            case "a": // Static
            case "h": // Random white pixels
            case "j": // All numbers stacked on top of each other
            case "l": // Random multicolored pixels
                newDisplay.DisplayObject = true;
                break;

            case "b": // A random letter
                do {
                    rand = UnityEngine.Random.Range(0, ALPHABET.Length);
                } while (rand == 23); // Can't pick X to disambiguate from "X", which means 5

                newDisplay.Text = ALPHABET[rand].ToString();
                break;

            case "c": // A number in any other font besides Ostrich Sans Heavy
                rand = UnityEngine.Random.Range(0, 10);
                newDisplay.Text = rand.ToString();

                rand = UnityEngine.Random.Range(1, TextFonts.Length);
                newDisplay.FontID = rand;
                newDisplay.FontSize = fontToFontSize[rand];
                break;

            case "d": // ← / ↑ / → / ↓
                rand = UnityEngine.Random.Range(0, ARROWS.Length);
                newDisplay.Text = ARROWS[rand].ToString();
                break;

            case "e": // Any port name
                rand = UnityEngine.Random.Range(0, PORT_NAMES.Length);
                newDisplay.Text = PORT_NAMES[rand].ToString();
                break;

            case "f": // Rapidly cycling through digits 0-9
            case "g": // Rapidly cycling through random letters
            case "n": // Rapidly cycling through 0-9 and A-Z
                newDisplay.CycleText = true;
                break;

            case "i": // Rapidly cycling through digits 0-9, and rapidly changing color
                newDisplay.CycleText = true;
                newDisplay.CycleColors = true;
                break;

            case "k": // Any number but rapidly changing color
                rand = UnityEngine.Random.Range(0, 10);
                newDisplay.Text = rand.ToString();
                newDisplay.CycleColors = true;
                break;

            case "m": // Any letter but rapidly changing color
                rand = UnityEngine.Random.Range(0, ALPHABET.Length);
                newDisplay.Text = ALPHABET[rand].ToString();
                newDisplay.CycleColors = true;
                break;

            case "o": // Any normal digit
                rand = UnityEngine.Random.Range(0, 10);
                newDisplay.Text = rand.ToString();
                break;
        }

        if (!newDisplay.CycleText && !newDisplay.DisplayObject && newDisplay.FontID == 0)
            newDisplay.FontSize = stringToFontSize[newDisplay.Text];

        return newDisplay;
    }

    // Updates every frame, currently used for the static
    private void Update() {
        staticIndex++;
        staticIndex %= (StaticTextures.Length * STATIC_FRAME_BUFFER);

        StaticRenderers[0].material.mainTexture = StaticTextures[staticIndex / STATIC_FRAME_BUFFER];
        StaticRenderers[1].material.mainTexture = StaticTextures[staticIndex / STATIC_FRAME_BUFFER];
        FullStaticRenderer.material.mainTexture = StaticTextures[staticIndex / STATIC_FRAME_BUFFER];
    }

    // Full static screen animation
    private IEnumerator DisplayStatic(float time) {
        staticCount++;
        FullStaticPlane.SetActive(true);

        yield return new WaitForSeconds(time);

        staticCount--;

        if (staticCount == 0)
            FullStaticPlane.SetActive(false);
    }


    // Formats the number modifiers for logging
    private string FormatTransformations(int side, int modifier) {
        string[] parts = new string[4];
        int partCount = 0;

        if (modifier % 2 == 1) {
            if (side == 0)
                parts[partCount] = "mirrored";

            else
                parts[partCount] = "strikethrough";

            partCount++;
        }

        if (modifier / 2 % 2 == 1) {
            if (side == 0)
                parts[partCount] = "strikethrough";

            else
                parts[partCount] = "upside-down";

            partCount++;
        }

        if (modifier / 4 % 2 == 1) {
            if (side == 0)
                parts[partCount] = "pixelated";

            else
                parts[partCount] = "mirrored";

            partCount++;
        }

        if (modifier / 8 % 2 == 1) {
            if (side == 0)
                parts[partCount] = "upside-down";

            else
                parts[partCount] = "pixelated";

            partCount++;
        }
        
        if (partCount == 0) // No modifiers
            return "has not been affected";

        else {
            var str = "is now ";

            for (int i = 0; i < partCount; i++) {
                str += parts[i];

                if (i == partCount - 2)
                    str += partCount == 2 ? " and " : ", and ";

                else if (i != partCount - 1)
                    str += ", ";
            }

            return str;
        }
    }

    // Formats the index numbers so it says in range 0-9
    private int FormatIndex(int pos) {
        while (pos < 0)
            pos += 10;

        pos %= 10;

        return pos;
    }
}
 