using System.Text.Json;
using FlexScoreboard.Backend.Lxns;

namespace FlexScoreboard.Backend.OAuth;

/// <summary>Pure mapping from raw OAuth /api/v0/user/* DTOs to camelCase output models.</summary>
public static class OAuthMapper
{
    public static OAuthUserInfo MapUser(LxnsOAuthUserProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);

        var id = AsString(profile.Id) ?? AsString(profile.UserId) ?? string.Empty;
        var name = !string.IsNullOrWhiteSpace(profile.Name)
            ? profile.Name.Trim()
            : (profile.Username ?? string.Empty).Trim();
        var email = string.IsNullOrWhiteSpace(profile.Email) ? null : profile.Email.Trim();
        return new OAuthUserInfo(
            Id: id,
            Name: name,
            Email: email,
            EmailVerified: AsBool(profile.EmailVerified),
            Permission: AsString(profile.Permission));
    }

    public static OAuthFriendsResponse MapFriends(LxnsOAuthFriendsResponse response)
    {
        ArgumentNullException.ThrowIfNull(response);
        var result = new OAuthFriendsResponse();
        foreach (var friend in response.Friends ?? new List<LxnsOAuthFriend>())
        {
            if (friend is null)
            {
                continue;
            }

            result.Friends.Add(new OAuthFriend
            {
                UserId = friend.UserId,
                Username = friend.Username,
                Remark = friend.Remark,
                IsFavorite = friend.IsFavorite,
                FriendsSince = AsString(friend.FriendsSince),
                Games = new OAuthFriendGames
                {
                    Maimai = MapFriendGame(friend.Games?.Maimai),
                    Chunithm = MapFriendGame(friend.Games?.Chunithm),
                },
            });
        }

        return result;
    }

    public static OAuthRankingEntry MapRankingEntry(LxnsOAuthFriendRankingEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return new OAuthRankingEntry
        {
            UserId = entry.UserId,
            Username = entry.Username,
            Remark = entry.Remark,
            Name = entry.Name,
            IconId = entry.IconId,
            CharacterId = entry.CharacterId,
            Achievements = entry.Achievements,
            DxScore = entry.DxScore,
            DxStar = entry.DxStar,
            Rate = entry.Rate,
            Fc = entry.Fc,
            Fs = entry.Fs,
            Score = entry.Score,
            Rank = entry.Rank,
            Clear = entry.Clear,
            FullCombo = entry.FullCombo,
            FullChain = entry.FullChain,
            OverPower = entry.OverPower,
            UploadTime = AsString(entry.UploadTime),
        };
    }

    public static OAuthCollectionItem MapCollectionItem(LxnsOAuthCollectionProp item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return new OAuthCollectionItem
        {
        Id = item.Id,
        Name = item.Name,
        Genre = item.Genre,
        Color = item.Color,
            Level = item.Level,
            Description = item.Description,
            ReleaseDate = item.ReleaseDate,
            Required = item.Required,
        };
    }

    private static OAuthFriendGame MapFriendGame(LxnsOAuthFriendGame? game)
    {
        if (game is null)
        {
            return new OAuthFriendGame();
        }

        OAuthFriendProfile? profile = null;
        if (game.Profile is { } source)
        {
            profile = new OAuthFriendProfile
            {
                Name = source.Name,
                Rating = source.Rating,
                CourseRank = source.CourseRank,
                ClassRank = source.ClassRank,
                Star = source.Star,
                RatingPossession = source.RatingPossession,
                Level = source.Level,
                RebornCount = source.RebornCount,
                OverPower = source.OverPower,
                OverPowerProgress = source.OverPowerProgress,
                Trophy = source.Trophy,
                Icon = source.Icon,
                ClassEmblem = source.ClassEmblem,
                Character = source.Character,
                UploadTime = AsString(source.UploadTime),
            };
        }

        return new OAuthFriendGame { State = game.State, Profile = profile };
    }

    private static string? AsString(JsonElement? element)
    {
        if (element is not { } value)
        {
            return null;
        }

        return value.ValueKind switch
        {
            JsonValueKind.String => value.GetString(),
            JsonValueKind.Number => value.GetRawText(),
            JsonValueKind.True => "true",
            JsonValueKind.False => "false",
            _ => null,
        };
    }

    private static bool? AsBool(JsonElement? element)
    {
        if (element is not { } value)
        {
            return null;
        }

        return value.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            JsonValueKind.Number => value.TryGetInt64(out var number) ? number != 0 : null,
            JsonValueKind.String => bool.TryParse(value.GetString(), out var parsed) ? parsed : null,
            _ => null,
        };
    }
}
