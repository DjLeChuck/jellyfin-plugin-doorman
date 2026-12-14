using System;
using System.Collections.Generic;
using System.Linq;
using Jellyfin.Data.Enums;
using Jellyfin.Database.Implementations.Entities;
using Jellyfin.Plugin.NetworkAccess.Configuration;
using MediaBrowser.Model.Entities;

namespace Jellyfin.Plugin.NetworkAccess.Index;

// The range of every video, in one query: IMediaStreamRepository only reads one item at a time.
internal static class VideoRanges
{
    // Videos absent from the result are SDR, or have no probed video stream: no range criterion matches them.
    public static Dictionary<Guid, VideoRangeCategory> Read(IQueryable<MediaStreamInfo> streams)
    {
        // Only the columns the core derives the range from.
        var videoStreams = streams
            .Where(s => s.StreamType == MediaStreamTypeEntity.Video)
            .Select(s => new
            {
                s.ItemId,
                s.StreamIndex,
                s.CodecTag,
                s.ColorTransfer,
                s.ColorPrimaries,
                s.ColorSpace,
                s.DvProfile,
                s.RpuPresentFlag,
                s.BlPresentFlag,
                s.DvBlSignalCompatibilityId,
                s.Hdr10PlusPresentFlag,
            })
            .AsEnumerable();

        var ranges = new Dictionary<Guid, VideoRangeCategory>();
        foreach (var item in videoStreams.GroupBy(s => s.ItemId))
        {
            // The first video stream is the one the core plays.
            var stream = item.MinBy(s => s.StreamIndex)!;
            var category = CategoryOf(new MediaStream
            {
                Type = MediaStreamType.Video,
                CodecTag = stream.CodecTag,
                ColorTransfer = stream.ColorTransfer,
                ColorPrimaries = stream.ColorPrimaries,
                ColorSpace = stream.ColorSpace,
                DvProfile = stream.DvProfile,
                RpuPresentFlag = stream.RpuPresentFlag,
                BlPresentFlag = stream.BlPresentFlag,
                DvBlSignalCompatibilityId = stream.DvBlSignalCompatibilityId,
                Hdr10PlusPresentFlag = stream.Hdr10PlusPresentFlag,
            }.VideoRangeType);

            if (category is { } value)
            {
                ranges[item.Key] = value;
            }
        }

        return ranges;
    }

    internal static VideoRangeCategory? CategoryOf(VideoRangeType type) => type switch
    {
        VideoRangeType.Unknown or VideoRangeType.SDR => null,
        VideoRangeType.HDR10 or VideoRangeType.HDR10Plus => VideoRangeCategory.Hdr10,
        VideoRangeType.HLG => VideoRangeCategory.Hlg,
        VideoRangeType.DOVI => VideoRangeCategory.DolbyVision,
        // The remaining types are Dolby Vision variants, and so would be one added by a later Jellyfin.
        _ => VideoRangeCategory.DolbyVisionWithFallback,
    };
}
