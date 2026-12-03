using System.Collections;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

public class VoucherListeningTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private VoucherAdventureController game;

    [UnityTest]
    public IEnumerator UnsolvedAndReviewedOffersUseTheRightTextAtEveryDifficulty()
    {
        yield return new EnterPlayMode();
        EditorSceneManager.LoadSceneInPlayMode("Assets/Scenes/HokkienVoucherAdventure.unity",
            new LoadSceneParameters(LoadSceneMode.Single));
        yield return null;
        game = Object.FindFirstObjectByType<VoucherAdventureController>();
        Assert.That(game, Is.Not.Null);

        foreach (int difficulty in new[] { 0, 1, 2 })
        {
            Field<Button[]>("difficultyButtons")[difficulty].onClick.Invoke();
            Call("InitializeGameState");
            // Inject the same node shape as the service, without creating a real player session.
            Set("activeVendorIndex", 0);
            Set("usingBackendDialogue", true);
            Set("vendorFlowActive", true);
            Field<GameObject>("standardDialoguePanel").SetActive(true);
            var node = new DialogueResponseData
            {
                dialogue = new DialogueContent
                {
                    text = "The second one is half price.",
                    translation_HAN = "第二個半價。",
                    translation_POJ = "Ū, tē-jī ê pòaⁿ-kè."
                },
                options = new[] { new DialogueOption
                {
                    text = "Thanks. I'll work out the price. / 多謝，我來算看覓。",
                    events = new[] { new DialogueEvent {
                        event_type = "VOUCHER_OFFER_REVEALED", metadata = "{\"vendor_index\":0}"
                    } }
                } }
            };
            // Each case starts in the same audio mode as opening a new stall.
            var modeField = game.GetType().GetField("voucherLanguageMode", Private);
            modeField.SetValue(game, System.Enum.Parse(modeField.FieldType, "Audio"));
            var language = Field<Button>("standardLanguageButton");
            var panel = Field<GameObject>("standardDialoguePanel");
            Assert.That(language.transform.Find("Image").gameObject.activeSelf, Is.True);
            Assert.That(language.transform.parent.Find("VoucherEnglishHelp"), Is.Null);
            var greeting = new DialogueResponseData
            {
                dialogue = new DialogueContent {
                    text = "Fresh pepper buns are $8 each.", translation_HAN = "新鮮的胡椒餅，一個八箍。",
                    translation_POJ = "Sin-chhiⁿ ê hô͘-chio-piáⁿ, chi̍t ê peh kho͘."
                },
                options = new[] { new DialogueOption {
                    text = "Do you have a special offer today? / 今仔日有特價無？", next_node = "n_va_v1_offer"
                } }
            };
            Call("ShowBackendDialogueNode", greeting, 0);
            var dialogue = Field<TMP_Text>("standardDialogueText");
            var options = Field<Transform>("standardOptionsContainer");
            var reply = options.GetChild(options.childCount - 1).GetComponentInChildren<TMP_Text>(true);
            for (int click = 0; click < 4; click++)
            {
                language.onClick.Invoke();
                Assert.That(dialogue.text, Does.Not.Contain("$8").And.Not.Contain("八箍"));
                Assert.That(dialogue.text, Does.Contain(click % 2 == 0 ? greeting.dialogue.translation_POJ : "Listen to the vendor."));
                Assert.That(reply.text, Is.EqualTo(greeting.options[0].text));
            }
            greeting.dialogue.translation_POJ = null;
            Call("ApplyVoucherDialogueLanguage");
            Assert.That(language.gameObject.activeSelf, Is.False);
            Assert.That(dialogue.text, Does.Not.Contain("$8").And.Not.Contain("八箍"));

            Call("ShowBackendDialogueNode", node, 0);
            Assert.That(dialogue.text, Does.Contain("Audio unavailable"));
            Assert.That(dialogue.text, Does.Not.Contain("半價").And.Not.Contain("half price"));
            var confirm = options.GetChild(options.childCount - 1).GetComponent<Button>();
            language.onClick.Invoke();
            Assert.That(confirm.GetComponentInChildren<TMP_Text>(true).text, Is.EqualTo(node.options[0].text));
            Assert.That(dialogue.text, Does.Contain(node.dialogue.translation_POJ));
            Assert.That(Field<bool[]>("hintedVendors")[0], Is.False);

            confirm.onClick.Invoke();
            Assert.That(Field<bool[]>("offerUnlocked")[0], Is.True);
            Assert.That(panel.activeSelf, Is.False);
            Assert.That(Field<TMP_Text>("purchaseDeal").text, Does.Contain(node.dialogue.translation_POJ));
            Field<Button>("offerPojButton").onClick.Invoke();
            Assert.That(Field<TMP_Text>("purchaseDeal").text, Does.Not.Contain(node.dialogue.translation_POJ));
            int limit = 3 - difficulty;
            var hint = Field<Button>("hintButton");
            var hintLabel = Field<TMP_Text>("hintButtonLabel");
            var hintText = Field<TMP_Text>("hintText");
            Assert.That(hintLabel.text, Does.Contain($"0/{limit}"));
            hint.onClick.Invoke();
            string firstHint = hintText.text;
            Assert.That(firstHint, Is.Not.Empty);
            SubmitPrice("1");
            Assert.That(Field<TMP_Text>("priceFeedback").text, Does.Not.Contain("50%"));
            Assert.That(hintLabel.text, Does.Contain($"1/{limit}"));
            Assert.That(hintText.text, Is.EqualTo(firstHint));
            Call("ShowPriceCheckPanel");
            Assert.That(hintText.text, Is.EqualTo(firstHint));
            for (int level = 2; level <= limit; level++)
            {
                string previous = hintText.text;
                hint.onClick.Invoke();
                Assert.That(hintText.text, Is.Not.EqualTo(previous));
                Assert.That(hintLabel.text, Does.Contain($"{level}/{limit}"));
            }
            Assert.That(hint.interactable, Is.False);
            Assert.That(Field<bool[]>("hintedVendors")[0], Is.True);
            Call("RefreshOfferDetails");
            Assert.That(Field<TMP_Text[]>("detailOfferTexts")[0].text, Is.EqualTo("—"));
            Assert.That(Field<TMP_Text[]>("detailUnitTexts")[0].text, Is.EqualTo("—"));

            SubmitPrice("4");
            Assert.That(hintLabel.text, Does.Contain($"0/{limit}"));
            Assert.That(hintText.text, Is.Empty);
            Assert.That(Field<bool[]>("solvedOffers")[0], Is.False);
            SubmitPrice("4");
            hint.onClick.Invoke();
            Assert.That(hintText.text, Does.Contain("whole purchase"));
            SubmitPrice("12");
            if (difficulty == 2)
            {
                Assert.That(Field<bool[]>("solvedOffers")[0], Is.False);
                Call("RefreshOfferDetails");
                Assert.That(Field<TMP_Text[]>("detailOfferTexts")[0].text, Is.EqualTo("—"));
                SubmitPrice("15");
            }
            Assert.That(Field<bool[]>("solvedOffers")[0], Is.True);
            Assert.That(Field<TMP_Text>("basketDeal").text, Does.Contain("第二個半價"));
            Set("usingBackendDialogue", true);
            Call("ShowBackendDialogueNode", node, 0);
            foreach (string translation in new[] { node.dialogue.text, node.dialogue.translation_HAN, node.dialogue.translation_POJ })
            {
                language.onClick.Invoke();
                Assert.That(dialogue.text, Does.Contain(translation));
            }
            Call("RefreshOfferDetails");
            Assert.That(Field<TMP_Text[]>("detailOfferTexts")[0].text, Is.Not.EqualTo("—"));
            Assert.That(Field<TMP_Text[]>("detailOfferTexts")[1].text, Is.EqualTo("—"));
            yield return null;
        }
    }

    private void SubmitPrice(string dollars)
    {
        Set("enteredPriceText", dollars);
        Field<Button>("checkPriceButton").onClick.Invoke();
    }

    [UnityTest]
    public IEnumerator OlderSessionUsesMaterializedPricesAndKeepsHintProgressPerStall()
    {
        yield return new EnterPlayMode();
        EditorSceneManager.LoadSceneInPlayMode("Assets/Scenes/HokkienVoucherAdventure.unity",
            new LoadSceneParameters(LoadSceneMode.Single));
        yield return null;
        game = Object.FindFirstObjectByType<VoucherAdventureController>();
        string[] ids = { "pepper_bun", "chicken_wing_rice_roll", "hsinchu_pork_ball", "tube_rice_pudding", "steamed_taro_cake" };
        var offers = new VoucherOfferInstance[ids.Length];
        for (int i = 0; i < ids.Length; i++)
        {
            offers[i] = new VoucherOfferInstance
            {
                offer_id = ids[i], base_price_cents = 1250,
                parameters = new VoucherOfferParameters { second_item_rate = 0.5f, discount_rate = i == 1 ? 0.2f : 0.3f, amount_off_cents = 200 },
                questions = new[] {
                    new VoucherQuestionInstance { skill = "RULE_MEANING" },
                    new VoucherQuestionInstance { skill = "PRICE_CALCULATION" },
                    new VoucherQuestionInstance { skill = "TRANSFER", prompt_en = "Challenge: A different item costs $18.00." }
                }
            };
        }
        for (int difficulty = 0; difficulty < 3; difficulty++)
        {
            Field<Button[]>("difficultyButtons")[difficulty].onClick.Invoke();
            Set("usingVoucherBackendSession", true);
            Set("sessionOffersByIndex", offers);
            Call("InitializeGameState");
            var hint = Field<Button>("hintButton");
            var hintText = Field<TMP_Text>("hintText");
            int limit = 3 - difficulty;
            for (int question = 0; question < (difficulty == 2 ? 3 : 2); question++)
            {
                if (question > 0) Call("InitializeGameState");
                for (int vendor = 0; vendor < ids.Length; vendor++)
                {
                    Set("activeVendorIndex", vendor);
                    Field<int[]>("offerQuestionSteps")[vendor] = question;
                    Call("ShowPriceCheckPanel");
                    Assert.That(hintText.text, Is.Empty);
                    for (int step = 1; step <= limit; step++)
                    {
                        string before = hintText.text;
                        hint.onClick.Invoke();
                        Assert.That(hintText.text, Is.Not.Empty.And.Not.EqualTo(before), ids[vendor]);
                        if (question == 0 && vendor == 4) Assert.That(hintText.text, Does.Not.Contain("$2"));
                        if (question == 0 && vendor == 3) Assert.That(hintText.text, Does.Not.Contain("$0"));
                    }
                    Assert.That(hint.interactable, Is.False);
                    if (question == 1 && difficulty == 0) Assert.That(hintText.text, Does.Contain("$12.50"));
                    if (question == 2) Assert.That(hintText.text, Does.Contain("$18.00"));
                }
                Set("activeVendorIndex", 0);
                Call("ShowPriceCheckPanel");
                Assert.That(Field<TMP_Text>("hintButtonLabel").text, Does.Contain($"{limit}/{limit}"));
            }
        }
    }

    [UnityTest]
    public IEnumerator PracticeSettingsPreviewAndStallDifficulty()
    {
        yield return new EnterPlayMode();
        EditorSceneManager.LoadSceneInPlayMode("Assets/Scenes/HokkienVoucherAdventure.unity",
            new LoadSceneParameters(LoadSceneMode.Single));
        yield return null;
        game = Object.FindFirstObjectByType<VoucherAdventureController>();
        Call("InitializeGameState");
        Assert.That(Field<Button>("practiceButton").gameObject.activeSelf, Is.False);
        var stalls = new VoucherStallDifficulty[5];
        var vendors = new VoucherSessionVendor[5];
        var ids = (string[])typeof(VoucherAdventureController).GetField("VoucherVendorIds",
            BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
        for (int i = 0; i < stalls.Length; i++)
        {
            stalls[i] = new VoucherStallDifficulty { offer_instance_id = $"offer-{i}" };
            vendors[i] = new VoucherSessionVendor { vendor_id = ids[i], offer_instance_id = $"offer-{i}" };
        }
        stalls[0].locked_difficulty = "hard";
        var initial = new VoucherPracticeState { revision = 1, default_difficulty = "hard",
            speed_bonus_eligible = true, stalls = stalls };
        Call("ConfigureVoucherSession", new VoucherSessionData { difficulty = "hard", vendors = vendors, practice = initial });
        Call("InitializeGameState");
        Field<Button>("practiceButton").onClick.Invoke();
        Assert.That(Field<Button>("practiceConfirm").interactable, Is.False);
        Field<Button[]>("practiceChoices")[1].onClick.Invoke();
        Assert.That(Field<TMP_Text>("practiceStatus").text, Does.Contain("4 stalls unopened"));
        Assert.That(Field<TMP_Text>("practiceDescription").text, Does.Contain("90-second"));
        Field<Button>("practiceClose").onClick.Invoke();
        Assert.That(initial.default_difficulty, Is.EqualTo("hard"));
        Assert.That(Field<bool>("speedBonusAvailable"), Is.True);
        var saved = new VoucherPracticeState { revision = 2, default_difficulty = "medium", stalls = stalls };
        Call("ApplyPractice", saved);
        Set("usingVoucherBackendSession", false);
        foreach (int i in new[] { 0, 1 })
        {
            Set("activeVendorIndex", i);
            Call("ShowPriceCheckPanel");
            Assert.That(Field<TMP_Text>("hintButtonLabel").text, Does.Contain(i == 0 ? "0/1" : "0/2"));
            Assert.That(Field<TMP_Text>("purchasePrice").text, Does.Contain(i == 0 ? "of 3" : "of 2"));
        }
        Assert.That(Field<TMP_Text>("taskText").text, Does.Contain("Transfer 0/1"));
        Assert.That(Field<bool>("speedBonusAvailable"), Is.False);
        for (int i = 1; i < stalls.Length; i++) stalls[i].locked_difficulty = "medium";
        Call("RefreshPracticeSettings", (object)null);
        Assert.That(Field<TMP_Text>("practiceDescription").text, Does.Contain("All stalls have started"));
        Assert.That(Field<Button>("practiceConfirm").interactable, Is.False);
    }

    [UnityTest]
    public IEnumerator UnfinishedPracticePreviewsAffectedStallsAndKeepsSeenHints()
    {
        yield return new EnterPlayMode();
        EditorSceneManager.LoadSceneInPlayMode("Assets/Scenes/HokkienVoucherAdventure.unity",
            new LoadSceneParameters(LoadSceneMode.Single));
        yield return null;
        game = Object.FindFirstObjectByType<VoucherAdventureController>();
        string[] ids = (string[])typeof(VoucherAdventureController).GetField("VoucherVendorIds",
            BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
        var vendors = new VoucherSessionVendor[ids.Length];
        var stalls = new VoucherStallDifficulty[ids.Length];
        for (int i = 0; i < ids.Length; i++)
        {
            vendors[i] = new VoucherSessionVendor { vendor_id = ids[i], offer_instance_id = ids[i] };
            stalls[i] = new VoucherStallDifficulty { vendor_id = ids[i], offer_instance_id = ids[i], locked_difficulty = "easy" };
        }
        var initial = new VoucherPracticeState { supports_unfinished = true, default_difficulty = "easy", stalls = stalls };
        Call("ConfigureVoucherSession", new VoucherSessionData { difficulty = "easy", vendors = vendors, practice = initial });
        Call("InitializeGameState");
        Set("usingVoucherBackendSession", false);
        Field<bool[]>("solvedOffers")[1] = true;
        Set("activeVendorIndex", 0);
        Call("ShowPriceCheckPanel");
        var texts = new string[3];
        for (int i = 0; i < texts.Length; i++)
        {
            Field<Button>("hintButton").onClick.Invoke();
            texts[i] = Field<TMP_Text>("hintText").text;
        }
        Field<Button>("practiceButton").onClick.Invoke();
        Field<Button[]>("practiceChoices")[2].onClick.Invoke();
        Assert.That(Field<TMP_Text>("practiceStatus").text, Does.Contain("4 stalls"));
        Assert.That(Field<TMP_Text>("practiceConfirmLabel").text, Is.EqualTo("Use Hard for remaining stalls"));
        Field<Button>("practiceClose").onClick.Invoke();
        foreach (var stall in stalls)
            if (stall.vendor_id != ids[1]) stall.locked_difficulty = "hard";
        Call("ApplyPractice", new VoucherPracticeState { supports_unfinished = true, default_difficulty = "hard", revision = 1, stalls = stalls });
        Call("ShowPriceCheckPanel");
        Assert.That(Field<TMP_Text>("hintButtonLabel").text, Does.Contain("1/1"));
        Assert.That(Field<Button>("hintButton").interactable, Is.False);
        foreach (var expected in texts)
        {
            Field<Button>("reviewHintsButton").onClick.Invoke();
            Assert.That(Field<TMP_Text>("hintText").text, Is.EqualTo(expected));
        }
    }

    [UnityTest]
    public IEnumerator PracticeNudgesPreviewWithoutChangingDifficulty()
    {
        yield return new EnterPlayMode();
        EditorSceneManager.LoadSceneInPlayMode("Assets/Scenes/HokkienVoucherAdventure.unity",
            new LoadSceneParameters(LoadSceneMode.Single));
        yield return null;
        game = Object.FindFirstObjectByType<VoucherAdventureController>();
        void StartVisit(string difficulty, bool supported = true)
        {
            Call("ConfigureVoucherSession", new VoucherSessionData { difficulty = difficulty,
                practice = new VoucherPracticeState { supports_unfinished = supported, default_difficulty = difficulty,
                    speed_bonus_eligible = difficulty == "hard", stalls = new VoucherStallDifficulty[0] } });
            Call("InitializeGameState");
            Set("usingVoucherBackendSession", false);
        }
        void EnterQuestions(int vendor)
        {
            Set("activeVendorIndex", vendor);
            Set("vendorFlowActive", true);
            Call("ShowPurchasePanel");
        }
        var gentle = Field<Button>("gentleNudge");
        var stretch = Field<Button>("stretchNudge");
        var hint = Field<Button>("hintButton");

        StartVisit("hard");
        EnterQuestions(0);
        SubmitPrice("1");
        SubmitPrice("1");
        Assert.That(Field<TMP_Text>("priceFeedback").text, Does.Contain("hint is available"));
        Assert.That(gentle.gameObject.activeInHierarchy, Is.False);
        hint.onClick.Invoke();
        SubmitPrice("1");
        Assert.That(gentle.gameObject.activeInHierarchy, Is.True);
        Assert.That(gentle.GetComponentInChildren<TMP_Text>(true).text, Is.EqualTo("Extra hint options"));
        gentle.onClick.Invoke();
        Assert.That(Field<TMP_Text>("practiceTitle").text, Is.EqualTo("Extra hints"));
        Assert.That(Field<TMP_Text>("practiceCloseLabel").text, Is.EqualTo("Keep going"));
        Assert.That(Field<TMP_Text>("practiceConfirmLabel").text, Does.Contain("Use Medium"));
        Assert.That(Field<TMP_Text>("practiceDescription").text, Does.Contain("speed bonus"));
        Assert.That(Field<VoucherPracticeState>("practice").default_difficulty, Is.EqualTo("hard"));
        Field<Button>("practiceClose").onClick.Invoke();
        Assert.That(Field<GameObject>("priceCheckPanel").activeInHierarchy, Is.True);
        Assert.That(Field<int[]>("offerQuestionAttempts")[0], Is.EqualTo(3));
        Assert.That(gentle.gameObject.activeInHierarchy, Is.True);
        Call("CloseDialogue");
        Assert.That(gentle.gameObject.activeSelf, Is.False);

        StartVisit("easy");
        EnterQuestions(0);
        for (int i = 0; i < 4; i++) SubmitPrice("1");
        Assert.That(gentle.gameObject.activeInHierarchy, Is.False);

        foreach (bool useHint in new[] { true, false })
        {
            StartVisit("easy");
            EnterQuestions(0);
            if (useHint) Field<Button>("hintButton").onClick.Invoke();
            SubmitPrice("4");
            SubmitPrice("12");
            Assert.That(stretch.gameObject.activeInHierarchy, Is.False);
            Call("CloseDialogue");
            EnterQuestions(1);
            SubmitPrice("2");
            SubmitPrice("8");
            Assert.That(stretch.gameObject.activeInHierarchy, Is.EqualTo(!useHint));
        }
        Assert.That(stretch.GetComponentInChildren<TMP_Text>(true).text, Is.EqualTo("Try Medium next?"));
        stretch.onClick.Invoke();
        Assert.That(Field<TMP_Text>("practiceTitle").text, Is.EqualTo("A bigger challenge"));
        Assert.That(Field<TMP_Text>("practiceCloseLabel").text, Is.EqualTo("Not now"));
        Assert.That(Field<TMP_Text>("practiceConfirmLabel").text, Does.Contain("Use Medium"));
        Field<Button>("practiceClose").onClick.Invoke();
        Assert.That(Field<GameObject>("basketPanel").activeInHierarchy, Is.True);
        Assert.That(Field<VoucherPracticeState>("practice").default_difficulty, Is.EqualTo("easy"));
        StartVisit("easy");
        EnterQuestions(0);
        SubmitPrice("4");
        SubmitPrice("12");
        Call("CloseDialogue");
        for (int i = 2; i < 5; i++) Field<bool[]>("solvedOffers")[i] = true;
        EnterQuestions(1);
        SubmitPrice("2");
        SubmitPrice("8");
        Assert.That(stretch.gameObject.activeInHierarchy, Is.False);
        StartVisit("hard", false);
        EnterQuestions(0);
        for (int i = 0; i < 3; i++) SubmitPrice("1");
        Assert.That(gentle.gameObject.activeInHierarchy, Is.False);
    }

    [UnityTearDown]
    public IEnumerator LeavePlayMode()
    {
        if (Application.isPlaying) yield return new ExitPlayMode();
    }

    private T Field<T>(string name) => (T)game.GetType().GetField(name, Private).GetValue(game);
    private void Set(string name, object value) => game.GetType().GetField(name, Private).SetValue(game, value);
    private void Call(string name, params object[] args) => game.GetType().GetMethod(name, Private).Invoke(game, args);
}
