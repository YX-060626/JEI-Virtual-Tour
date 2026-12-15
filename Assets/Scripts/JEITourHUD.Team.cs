using TMPro;
using UnityEngine;
using UnityEngine.UI;

public partial class JEITourHUD
{
    // One entry drives both the directory and the four sections of a member's profile.
    static readonly (string name, string role, string summary, (string title, string body)[] work)[] Members =
    {
        ("Xuan You", "Project Lead, Lead Developer & Gameplay Designer",
            "Story, core systems, chase mechanics, puzzles and delivery.",
            new[]
            {
                ("Project direction", "Planned milestones, assigned tasks and coordinated GitHub merges. Led the demo video, release build and deployment."),
                ("Tour and archive systems", "Designed the story, photographed the institute and built the player controls, archive journal, floor maps and lighting sequences."),
                ("Dean Gao and the chase", "Designed patrols, sight and sound detection, stamina limits and escape routes. Set the rules for capture and checkpoint recovery."),
                ("Puzzle design", "Designed the three-ring lock and lift circuit puzzle, including clues, interaction rules and feedback for each solution.")
            }),
        ("Zhining Wang", "Core Developer & Building Interaction Systems Lead",
            "Building generation, interactive systems, performance and Trello.",
            new[]
            {
                ("Building generation", "Developed the floor generation scripts and aligned rooms, stairs and lift shafts. Checked that rebuilding the scene preserved fixtures and colliders."),
                ("Doors and lifts", "Implemented door interactions, lift calls, floor selection and automatic closing. Linked the lift controls to the power failure puzzle."),
                ("Integration and performance", "Refined collision handling, camera switching and building overview controls. Compared frame times and reduced unnecessary rendering."),
                ("Trello and coordination", "Maintained the Trello board, tracked owners and due dates, and followed reported bugs through fixes and retesting.")
            }),
        ("Tianrui Hu", "3D Environment & Level Designer",
            "Campus architecture, interiors, signage and exploration routes.",
            new[]
            {
                ("Campus design", "Used photographs of the institute to guide the facade, windows and entrances. Planned the paths, planting and lighting around the building."),
                ("Interior spaces", "Arranged classrooms, offices, the library and the attic archive. Coordinated the stone stairs, timber handrails and dark metalwork."),
                ("Signs and puzzle props", "Placed room signs, archive stacks and puzzle clues. Checked that players could see the signs and reach the controls."),
                ("Routes and sightlines", "Checked routes from the stairs and lifts to each archive. Adjusted furniture and sightlines so players could spot exits during a chase.")
            }),
        ("Yuqing Zou", "3D Character Artist & UI/UX Designer",
            "Player model, both versions of Dean Gao and interface design.",
            new[]
            {
                ("Player character", "Modelled the player character and refined facial features, proportions and clothing materials for the third-person view."),
                ("Dean Gao", "Created the friendly and angry versions of Dean Gao. Adjusted the eyes, brows and mouth, then compared both character prefabs in Unity."),
                ("Menus and archives", "Designed the menus, controls guide and terminal screens. Refined the photo viewer, captions and archive journal."),
                ("Gameplay feedback", "Designed map markers, task prompts and the lung-shaped stamina gauge. Checked text size, spacing and readability across resolutions.")
            }),
        ("Pengyang Liu", "Content Designer, Archive & Audio Coordinator",
            "Photo records, English clues, subtitles and sound design.",
            new[]
            {
                ("Photographic archive", "Organised 29 photographs into six sets. Checked that each photo ID matched its thumbnail, full image and position in the journal."),
                ("English captions and clues", "Checked captions against campus records. Edited mission prompts and puzzle clues to guide players without giving away solutions."),
                ("Dialogue and music", "Matched Dean Gao's subtitles to her lines during patrols and chases. Balanced speech, music and room ambience and checked audio credits."),
                ("Interaction and puzzle sounds", "Timed footsteps, doors, lifts and flashlight sounds to player actions. Chose distinct cues for ring turns, failed attempts and circuit repairs.")
            }),
        ("Minghong Lin", "QA Lead & Supporting Developer",
            "Test planning, issue reproduction, fixes and regression testing.",
            new[]
            {
                ("Test planning", "Mapped test routes for the main story and free exploration. Recorded the steps, expected behaviour and result for each test case."),
                ("Movement and navigation", "Checked doors, lifts, stairs and campus boundaries. Tested view switching, flashlight direction and floor changes on the map."),
                ("Story and puzzle testing", "Checked photo progress, chase triggers and checkpoint recovery. Tested puzzle retries, reopening a puzzle and completing the story."),
                ("Fixes and regression tests", "Documented bugs with locations, screenshots and logs. Helped adjust scripts, colliders and UI, then retested fixes and related features.")
            })
    };

    int teamPage;
    RectTransform directory, profile;
    TMP_Text teamTitle, teamSeries, teamCounter, profileRole;
    readonly TMP_Text[] workTitles = new TMP_Text[4], workBodies = new TMP_Text[4];
    readonly Image[] teamMarkers = new Image[Members.Length + 1];
    Button teamBack, teamIndex, teamCredits, teamPrevious, teamNext;

    CanvasGroup BuildTeam()
    {
        var screen = CreatePage("Development team");
        Fill((RectTransform)screen.transform, new Color32(7, 14, 24, 238));
        var pageRect = Anchor(screen.transform, "Team pages", Vector2.one * .5f, Vector2.one * .5f,
            new Vector2(1600, 900), Vector2.zero);
        var divider = new Color32(144, 165, 187, 82);
        var middle = TextAlignmentOptions.MidlineLeft;
        Rule(pageRect, 84, 48, 52);
        teamSeries = Label(pageRect, "Series", 154, 32, 980, 32, 17, Accent, middle);
        teamSeries.characterSpacing = 11;
        teamTitle = Title(pageRect, "Development Team", 82, 62, 1180, 79, 56, middle);
        teamCounter = Label(pageRect, "Page count", 1286, 57, 226, 45, 28, Ivory, TextAlignmentOptions.MidlineRight);
        for (int i = 0; i < teamMarkers.Length; i++)
            teamMarkers[i] = Fill(Place(pageRect, "Page marker", 1296 + 32 * i, 116, 24, 3), divider);
        Fill(Place(pageRect, "Header rule", 84, 153, 1432, 1), divider);
        Rule(pageRect, 84, 153, 198);

        directory = Place(pageRect, "Team directory", 84, 171, 1432, 600);
        float rowHeight = directory.rect.height / Members.Length;
        for (int i = 0; i < Members.Length; i++)
        {
            var member = Members[i];
            int pageNumber = i + 1;
            var row = Place(directory, member.name, 0, i * rowHeight, 1432, rowHeight - 2);
            var button = row.gameObject.AddComponent<Button>();
            button.targetGraphic = Fill(row, Color.white, true, roundedSprite);
            button.navigation = new Navigation { mode = Navigation.Mode.Vertical };
            var colors = button.colors;
            colors.normalColor = Color.clear;
            colors.selectedColor = new Color32(78, 107, 139, 45);
            colors.highlightedColor = new Color32(89, 122, 156, 83);
            colors.pressedColor = new Color32(160, 119, 67, 130);
            button.colors = colors;
            JEIAudioUI.Bind(button);
            button.onClick.AddListener(() => SetTeamPage(pageNumber));
            Label(row, member.name, 98, 0, 386, rowHeight - 2, 32, Ivory, middle, FontStyles.Bold);
            Label(row, pageNumber.ToString("00"), 20, 0, 64, rowHeight - 2, 21, Accent, middle);
            Label(row, member.role, 500, 10, 856, 36, 25, Accent, middle, FontStyles.Bold);
            Label(row, member.summary, 500, 48, 856, 38, 22, Body, middle);
            Label(row, "→", 1362, 0, 52, rowHeight - 2, 30, Accent, TextAlignmentOptions.Center);
            if (i > 0) Fill(Place(row, "Row rule", 0, -1, 1432, 1), divider);
        }

        profile = Place(pageRect, "Team member", 84, 171, 1432, 600);
        profileRole = Label(profile, "Project role", 0, 5, 1432, 66, 32, Accent, middle);
        Fill(Place(profile, "Column rule", 715, 110, 1, 440), divider);
        for (int i = 0; i < workTitles.Length; i++)
        {
            float x = i % 2 * 768, y = 109 + i / 2 * 239;
            Rule(profile, x, y + 20, 33);
            workTitles[i] = Label(profile, "Responsibility", x + 50, y, 614, 41, 28, Ivory, middle, FontStyles.Bold);
            workBodies[i] = Label(profile, "Description", x, y + 62, 664, 162, 25, Body);
            workBodies[i].lineSpacing = 6;
        }

        Fill(Place(pageRect, "Footer rule", 84, 787, 1432, 1), divider);
        teamBack = AddButton(pageRect, "Back", 84, 809, 164, () => Show(Page.Main));
        teamCredits = AddButton(pageRect, "Credits", 264, 809, 194, () => Show(Page.Credits));
        teamIndex = AddButton(pageRect, "Team Index", 264, 809, 194, () => SetTeamPage(0));
        Label(pageRect, "Use the left and right arrow keys to turn pages.", 478, 809, 610, 64, 20, Body, TextAlignmentOptions.Center);
        teamPrevious = AddButton(pageRect, "Previous", 1100, 809, 200, () => SetTeamPage(teamPage - 1));
        teamNext = AddButton(pageRect, "Next", 1316, 809, 200, () => SetTeamPage(teamPage + 1), true);
        return screen;
    }

    void TurnTeamPage(int direction)
    {
        var button = direction < 0 ? teamPrevious : teamNext;
        if (button.IsInteractable()) button.onClick.Invoke();
    }

    void SetTeamPage(int index)
    {
        if (index < 0 || index > Members.Length) return;
        teamPage = index;
        bool overviewPage = index == 0;
        directory.gameObject.SetActive(overviewPage);
        profile.gameObject.SetActive(!overviewPage);
        teamCredits.gameObject.SetActive(overviewPage);
        teamIndex.gameObject.SetActive(!overviewPage);
        teamSeries.text = overviewPage ? "THE MISSING ARCHIVE" : "THE MISSING ARCHIVE    /    DEVELOPMENT TEAM";
        teamTitle.text = overviewPage ? "Development Team" : Members[index - 1].name;
        teamCounter.text = $"{index + 1:00}  /  {teamMarkers.Length:00}";
        for (int i = 0; i < teamMarkers.Length; i++)
            teamMarkers[i].color = i == index ? Accent : JEICinematicUI.Divider;
        if (!overviewPage)
        {
            var member = Members[index - 1];
            profileRole.text = member.role;
            for (int i = 0; i < member.work.Length; i++)
            {
                workTitles[i].text = member.work[i].title;
                workBodies[i].text = member.work[i].body;
            }
        }
        SetAvailable(teamPrevious, !overviewPage);
        SetAvailable(teamNext, index < Members.Length);
        team.alpha = .55f;
        if (eventSystem && team.gameObject.activeInHierarchy)
        {
            var selected = eventSystem.currentSelectedGameObject;
            if (!selected || !selected.activeInHierarchy || !selected.TryGetComponent(out Button control) || !control.IsInteractable())
                eventSystem.SetSelectedGameObject((overviewPage ? teamBack : teamIndex).gameObject);
        }

        static void SetAvailable(Button button, bool available)
        {
            button.interactable = available;
            button.GetComponentInChildren<TMP_Text>().color = available ? Ivory : new Color32(130, 142, 159, 255);
        }
    }
}
