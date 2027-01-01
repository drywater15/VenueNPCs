using System;
using System.Collections.Generic;
using System.Linq;

namespace VenueNpcs;

public static class Jobs
{
    public static readonly (string Name, int Way, string[] Lines)[] All =
    [
        ("Receptionist", 1, []),
        ("Host", 1, []),
        ("Guard", 2, ["Evening, {name}. Behave yourself.", "I have my eye on you, {name}.", "Move along, please."]),
        ("Bouncer", 2, ["No trouble tonight, {name}.", "Hands where I can see them, {name}.", "You're fine. For now."]),
        ("Bartender", 2, ["What can I get you, {name}?", "The usual, {name}?", "Pull up a stool."]),
        ("Waiter", 2, ["I'll be right with you, {name}.", "Can I bring you anything, {name}?"]),
        ("Waitress", 2, ["I'll be right with you, {name}.", "Can I bring you anything, {name}?"]),
        ("Chef", 2, ["Mind the stove, {name}. It's hot.", "Hungry already, {name}?", "Out of my kitchen, unless you wash dishes."]),
        ("Barista", 2, ["One coffee, {name}?", "Fresh pot, {name}. Good timing."]),
        ("Shopkeeper", 2, ["Take your time, {name}.", "Looking for something special, {name}?"]),
        ("Cashier", 2, ["Next, please!", "Did you find everything, {name}?"]),
        ("Merchant", 2, ["For you, {name}? A special price.", "Finest goods around, {name}."]),
        ("Tailor", 2, ["That would look good on you, {name}.", "Need something altered, {name}?"]),
        ("Blacksmith", 2, ["Mind the sparks, {name}.", "Need an edge on that, {name}?"]),
        ("Jeweler", 2, ["Something that sparkles, {name}?", "Look closely, {name}. But do not touch."]),
        ("Florist", 2, ["Flowers for someone, {name}?", "Smell these, {name}. Picked today."]),
        ("Alchemist", 2, ["Do not touch the green one, {name}.", "Careful, {name}. That bubbles for a reason."]),
        ("Librarian", 2, ["Quietly, please, {name}.", "Looking for a book, {name}?"]),
        ("Musician", 2, ["Any requests, {name}?", "This next one is for you, {name}."]),
        ("Dancer", 2, ["Care to dance, {name}?", "Enjoying the show, {name}?"]),
        ("DJ", 2, ["Any requests, {name}?", "Get on the floor, {name}!"]),
        ("Fortune teller", 2, ["I knew you would come, {name}.", "Shall we look at your future, {name}?"]),
        ("Stable hand", 2, ["Easy now, {name}. They spook.", "Yours is fed and brushed, {name}."]),
        ("Janitor", 2, ["Careful, {name}. Wet floor.", "I just cleaned that, {name}."]),
    ];

    private static readonly string[] Any = ["Hello, {name}.", "Can I help you, {name}?"];
    private static (string Name, int Way, string[] Lines)? Find(string job) =>
        All.Where(x => x.Name.Equals(job.Trim(), StringComparison.OrdinalIgnoreCase)).Select(x => ((string, int, string[])?)x).FirstOrDefault();

    public static int Way(string job) => Find(job)?.Way ?? 2;

    public static void Fill(Npc n)
    {
        static bool Empty(List<string> l) => l.All(x => x.Trim().Length == 0);
        if (n.Way == 2)
        {
            var known = All.SelectMany(x => x.Lines).Concat(Any).ToHashSet();
            if (Empty(n.Chats) || n.Chats.All(known.Contains))
                n.Chats = [.. Find(n.Card.Job) is { Lines.Length: > 0 } j ? j.Lines : Any];
        }
        else if (Empty(n.Greet) && Empty(n.GreetMany) && Empty(n.Bye) && Empty(n.ByeMany))
        {
            n.Greet = ["Welcome, {name}! Make yourself at home.", "Good evening, {name}. Lovely to see you."];
            n.GreetMany = ["Welcome, everyone! Come on in."];
            n.Bye = ["Safe travels, {name}! Come back soon."];
            n.ByeMany = ["Good night, everyone! Safe travels."];
        }
    }
}
