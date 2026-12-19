// --------------------------------------------------------------------------------------------------------------------
// <copyright file="StageFileTests.cs" company="Sundews">
// Copyright (c) Sundews. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace Sundew.Packaging.Tool.Development.Tests.Versioning;

using System;
using System.Collections.Generic;
using AwesomeAssertions;
using Moq;
using NUnit.Framework;
using Sundew.Packaging.Staging;
using Sundew.Packaging.Tool.Versioning;
using IFileSystem = Sundew.Packaging.Versioning.IO.IFileSystem;

[TestFixture]
public class StageFileTests
{
    private const string StageFilePath = @"C:\repo\artifacts\stage.json";
    private readonly Dictionary<string, string> files = new();
    private IFileSystem fileSystem = null!;

    [SetUp]
    public void Setup()
    {
        this.files.Clear();
        this.fileSystem = New.Mock<IFileSystem>();
        this.fileSystem.Setup(x => x.DirectoryExists(It.IsAny<string>())).Returns(true);
        this.fileSystem.Setup(x => x.WriteAllText(It.IsAny<string>(), It.IsAny<string>())).Callback<string, string>((path, contents) => this.files[path] = contents);
        this.fileSystem.Setup(x => x.FileExists(It.IsAny<string>())).Returns<string>(path => this.files.ContainsKey(path));
        this.fileSystem.Setup(x => x.ReadAllText(It.IsAny<string>())).Returns<string>(path => this.files[path]);
    }

    [TestCase(true)]
    [TestCase(false)]
    public void TryRead_When_TheFileWasWrittenFromASelectedStage_Then_HotfixBranchShouldRoundTrip(bool isHotfixBranch)
    {
        var selectedStage = new SelectedStage(new Stage(null, "https://push.example", null, null, null, "production", "prod", true, "https://feed.example", null, Array.Empty<string>(), null, true, BuildPromotion.None))
        {
            IsHotfixBranch = isHotfixBranch,
        };
        StageFile.Write(this.fileSystem, StageFilePath, StageFile.Create(selectedStage));

        var result = StageFile.TryRead(this.fileSystem, StageFilePath, out var content, out var error);

        result.Should().BeTrue(error);
        this.files[StageFilePath].Should().Contain($@"""hotfixBranch"": {(isHotfixBranch ? "true" : "false")}");
        content.HotfixBranch.Should().Be(isHotfixBranch);
        content.Schema.Should().Be(StageFile.SchemaVersion);
        var readStage = StageFile.ToSelectedStage(content, null, null, null);
        readStage.IsHotfixBranch.Should().Be(isHotfixBranch);
        readStage.StageName.Should().Be("production");
        readStage.IsStableRelease.Should().BeTrue();
    }

    [Test]
    public void TryRead_When_HotfixBranchIsAbsent_Then_ItShouldBeFalse()
    {
        this.files[StageFilePath] = @"{""schema"":1,""stage"":""production"",""versionStage"":""prod"",""buildPromotion"":""none"",""isStable"":true}";

        var result = StageFile.TryRead(this.fileSystem, StageFilePath, out var content, out var error);

        result.Should().BeTrue(error);
        content.HotfixBranch.Should().BeFalse();
        StageFile.ToSelectedStage(content, null, null, null).IsHotfixBranch.Should().BeFalse();
    }
}
