using System.Globalization;
using System.Text.RegularExpressions;
using Difficulty = VoucherAdventureController.Difficulty;
using Skill = VoucherAdventureController.QuestionSkill;

internal static class VoucherHints
{
    internal static int Limit(Difficulty difficulty) => difficulty switch
    {
        Difficulty.Easy => 3,
        Difficulty.Medium => 2,
        _ => 1
    };

    internal static string Text(string offerId, Difficulty difficulty, Skill skill, int level,
        int baseCents, VoucherOfferParameters parameters, string prompt, string misconception)
    {
        bool meaning = skill == Skill.RuleMeaning;
        if (skill == Skill.Transfer)
        {
            var price = Regex.Match(prompt ?? "", @"\$\d+(?:\.\d{2})?");
            return price.Success
                ? $"Which price does {price.Value} replace? Which part of the vendor's offer still applies?"
                : "Which price changed in this challenge? Which part of the offer still applies?";
        }

        bool pair = offerId == "pepper_bun" || offerId == "tube_rice_pudding";
        string check = misconception switch
        {
            "SECOND_ITEM_ONLY" => "Does your amount cover just the second item or the whole purchase?",
            "DISCOUNT_AMOUNT_AS_FINAL_PRICE" => "Did you enter the saving or the amount you pay?",
            "FINAL_PRICE_AS_DISCOUNT_AMOUNT" => "Did you enter the amount you pay or the saving?",
            "NO_DISCOUNT_APPLIED" => "Compare your amount with the original price. Did you use the offer?",
            "BOTH_ITEMS_TREATED_AS_ONE_FULL_PRICE" => "Have you accounted for each item's price?",
            "FREE_ITEM_MEANS_TOTAL_IS_ZERO" => "Does the vendor describe both items the same way?",
            "NO_FREE_ITEM_APPLIED" => "Does the same charge apply to both items?",
            _ => null
        };
        if (difficulty == Difficulty.Hard)
        {
            if (check != null) return check;
            if (pair) return meaning ? "Which item does this question ask you to price?"
                : "Does your total account for both items under the offer?";
            return meaning ? "Are you finding the saving or the amount you pay?"
                : "Does your answer represent the amount the customer pays?";
        }

        string priceText = Money(baseCents);
        string hint;
        switch (offerId)
        {
            case "pepper_bun":
                string rate = Percent(parameters?.second_item_rate ?? 0.5f);
                if (level == 1) hint = "Listen for which bun the vendor mentions.";
                else if (difficulty == Difficulty.Medium) hint = meaning
                    ? "Which part of the original price applies to the second bun?"
                    : "Work out each bun's price separately. How do they combine?";
                else if (level == 2) hint = $"The first bun is full price. The second costs {rate} of its original price.";
                else hint = meaning ? $"Try: {priceText} × {rate} = ?"
                    : $"Try: {priceText} + ({priceText} × {rate}) = ?";
                break;
            case "chicken_wing_rice_roll":
            case "hsinchu_pork_ball":
                string discount = Percent(parameters?.discount_rate ?? (offerId == "chicken_wing_rice_roll" ? 0.2f : 0.3f));
                if (level == 1) hint = "Listen for how much of the original price the vendor takes off.";
                else if (difficulty == Difficulty.Medium) hint = meaning
                    ? "How could you use the original price to find the saving?"
                    : "Once you know the saving, how does it change the amount you pay?";
                else if (level == 2) hint = meaning
                    ? $"The saving is {discount} of the original price."
                    : $"Find {discount} of the original price, then take that saving off.";
                else hint = meaning ? $"Try: {priceText} × {discount} = ?"
                    : $"Try: {priceText} − ({priceText} × {discount}) = ?";
                break;
            case "tube_rice_pudding":
                if (level == 1) hint = "Listen for what the vendor says about getting the second pudding.";
                else if (difficulty == Difficulty.Medium) hint = meaning
                    ? "Does receiving an extra item always mean paying for another one?"
                    : "Compare the number you receive with the number you pay for.";
                else if (level == 2) hint = meaning
                    ? "Focus on the word that describes how you get the extra pudding."
                    : "The first pudding is full price. The second comes with it as a gift.";
                else hint = meaning ? "What amount would you enter for an item given as a gift?"
                    : $"Start with {priceText} for the first pudding. What extra charge belongs in the total?";
                break;
            case "steamed_taro_cake":
                if (level == 1) hint = "Replay the offer. Listen for a number followed by a money unit.";
                else if (difficulty == Difficulty.Medium) hint = meaning
                    ? "Which amount in the recording is the reduction on one cake?"
                    : "How does the reduction change what you pay for one cake?";
                else if (level == 2) hint = meaning
                    ? "The vendor names a fixed saving on one cake. Listen for that amount."
                    : "Take the saving for one cake away from its original price.";
                else hint = meaning ? "Replay the offer sentence. Which number comes just before the money unit?"
                    : $"Try: {priceText} − {Money(parameters?.amount_off_cents ?? 200)} = ?";
                break;
            default:
                hint = meaning ? "Listen for the condition attached to the offer."
                    : "How does the offer change what you pay?";
                break;
        }
        return check == null ? hint : $"{check} {hint}";
    }

    private static string Money(int cents) => "$" + (cents / 100m).ToString("0.00", CultureInfo.InvariantCulture);
    private static string Percent(float fraction) => (fraction * 100).ToString("0.##", CultureInfo.InvariantCulture) + "%";
}
