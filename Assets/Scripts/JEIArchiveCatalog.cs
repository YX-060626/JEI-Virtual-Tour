using System;
using UnityEngine;

/// <summary>A photograph supplied for the game and its stable catalog identifier.</summary>
[Serializable]
public sealed class JEIArchivePhoto
{
    public readonly string id;
    public readonly string title;
    public readonly string description;
    public readonly int category;
    public readonly int year;
    readonly string resourcePath;

    public Texture2D texture => Resources.Load<Texture2D>("Art/ArchivePhotos/" + resourcePath);
    public Texture2D thumbnail => Resources.Load<Texture2D>("Art/ArchiveThumbnails/" + resourcePath);

    public JEIArchivePhoto(int group, string path, string name, string details, int year = 0)
    {
        category = group;
        resourcePath = path;
        id = path.Replace('/', '.');
        title = name;
        description = details;
        this.year = year;
    }
}

public static class JEIArchiveCatalog
{
    public static readonly string[] CategoryNames =
    {
        "Exterior Architecture", "First Floor Records", "Second Floor Records",
        "Third Floor Records", "Fourth Floor Records", "Campus Events and Memories"
    };

    static JEIArchivePhoto Photo(int category, string path, string title, string description, int year = 0) =>
        new JEIArchivePhoto(category, path, title, description, year);

    /// <summary>Texture data is loaded only when a caller accesses the texture or thumbnail.</summary>
    public static JEIArchivePhoto[][] Load() => new[]
    {
        new[]
        {
            Photo(0, "Exterior/aerial_view", "JEI Building — Aerial View", "An elevated view of the institute building and its surrounding trees."),
            Photo(0, "Exterior/front_entrance", "Main Entrance", "The entrance to the institute building, with the entrance canopy and steps."),
            Photo(0, "Exterior/rear_entrance", "Rear Entrance", "A view of the rear entrance and covered walkway."),
            Photo(0, "Exterior/side_gate", "Side Gate", "A tree-lined approach to a side gate of the institute."),
            Photo(0, "Exterior/side_elevation", "Building Exterior", "The brick exterior of the institute building seen through the trees.")
        },
        new[]
        {
            Photo(1, "Floor01/classroom_108_entrance", "Room 108 Entrance", "The doorway of Room 108 on the first floor."),
            Photo(1, "Floor01/classroom_108_interior", "Inside Room 108", "Tables, chairs and display screens inside Room 108."),
            Photo(1, "Floor01/atrium", "First-floor Atrium", "A view across the open atrium and surrounding walkways."),
            Photo(1, "Floor01/corridor_01", "First-floor Corridor", "A first-floor corridor with windows and classroom doors."),
            Photo(1, "Floor01/corridor_02", "Atrium-side Corridor", "A first-floor corridor beside the atrium and staircase.")
        },
        new[]
        {
            Photo(2, "Floor02/seating_area", "Second-floor Seating Area", "A small seating area beside the windows and atrium railing."),
            Photo(2, "Floor02/corridor_01", "Second-floor Corridor", "The second-floor corridor overlooking the atrium."),
            Photo(2, "Floor02/corridor_02", "Second-floor Walkway", "A view along a corridor on the second floor.")
        },
        new[]
        {
            Photo(3, "Floor03/auditorium_303", "Room 303", "An audience seated in Room 303."),
            Photo(3, "Floor03/corridor_01", "Third-floor Corridor", "A third-floor corridor beside the staircase and atrium."),
            Photo(3, "Floor03/corridor_02", "Third-floor Walkway", "A corridor and railing overlooking the atrium.")
        },
        new[]
        {
            Photo(4, "Floor04/culture_centre", "Chinese Culture Experience Centre", "The entrance to the Chinese Culture Experience Centre on the fourth floor."),
            Photo(4, "Floor04/seating_area", "Fourth-floor Seating Area", "Sofas and tables arranged beside the fourth-floor windows."),
            Photo(4, "Floor04/corridor_01", "Fourth-floor Corridor", "A view along the fourth-floor atrium walkway."),
            Photo(4, "Floor04/corridor_02", "Fourth-floor Walkway", "The atrium and its surrounding walkway seen from the fourth floor."),
            Photo(4, "Floor04/glazed_room_entrance", "Fourth-floor Room Entrance", "A glazed room entrance beside the fourth-floor atrium.")
        },
        new[]
        {
            Photo(5, "Events/anniversary_group", "Fifth Anniversary", "A group photograph in the atrium during UK–China Exchange Week and the institute's fifth anniversary celebrations.", 2025),
            Photo(5, "Events/exchange_dance", "Exchange Day Performance", "Participants perform together during an institute exchange event.", 2024),
            Photo(5, "Events/dragon_dance", "Dragon Dance", "Participants hold a dragon dance figure during an activity."),
            Photo(5, "Events/manchester_delegation", "Manchester Delegation Visit", "Hubei University welcomes a delegation from the City of Manchester."),
            Photo(5, "Events/manle_music_festival", "Manle Music Festival", "International student Do Espirito Santo da Veiga Euclides sings “Boundless Oceans, Vast Skies” at the atrium's cross-cultural music festival.", 2025),
            Photo(5, "Events/manyouyuan_pitch_pot", "Pitch-Pot at Manyouyuan", "At the Manyouyuan cultural fair, an international student adjusts the throwing angle until a dart lands in the pot.", 2025),
            Photo(5, "Events/freshers_speech_final", "Freshers' English Speech Final", "The institute holds the final of its English speech contest for the 2026 intake."),
            Photo(5, "Events/uk_summer_camp", "Fourth UK Summer Camp", "Students complete the institute's fourth UK summer camp, with study sessions in Manchester and Cambridge.", 2026)
        }
    };
}
