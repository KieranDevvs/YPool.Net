using System;
using System.Linq;
using Xunit;
using YPool.Client.Core.Text;

namespace YPool.Client.Core.Tests;

/// <summary>Every <see cref="TextId"/> names a text of the English dictionary, the text its documentation gives.</summary>
public class TextIdTests
{
    /// <summary>The ids the client asks for that no dictionary has (it falls back to its own text, or shows "X").</summary>
    private static readonly TextId[] NotInTheDictionaries = [TextId.ForfeitConfirmation, TextId.IsChoosingBallType, TextId.ChooseBallType];

    [Fact]
    public void EveryIdHasAnEnglishText()
    {
        var english = ClientStrings.Load("us");

        foreach (var id in Enum.GetValues<TextId>().Except(NotInTheDictionaries))
        {
            Assert.True(english.TryGet(id) is not null, $"{id} has no English text");
        }

        foreach (var id in NotInTheDictionaries)
        {
            Assert.Null(english.TryGet(id));
        }

        Assert.Equal("Power", english[TextId.Power]);
        Assert.Equal("English", english[TextId.English]);
        Assert.Equal("Press space to shoot.", english[TextId.PressSpaceToShoot]);
    }

    [Fact]
    public void TheIdsAreDistinct() =>
        Assert.Equal(Enum.GetValues<TextId>().Length, Enum.GetValues<TextId>().Distinct().Count());
}
