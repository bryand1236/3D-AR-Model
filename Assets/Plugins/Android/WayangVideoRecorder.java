package com.wayangreal.ar;

import android.media.MediaCodec;
import android.media.MediaCodecInfo;
import android.media.MediaCodecList;
import android.media.MediaFormat;
import android.media.MediaMuxer;
import android.util.Log;

import java.nio.ByteBuffer;

public class WayangVideoRecorder {
    private static final String TAG = "WayangVideoRecorder";
    private static final String MIME_TYPE = "video/avc";

    private MediaCodec encoder;
    private MediaMuxer muxer;
    private int trackIndex = -1;
    private boolean muxerStarted = false;
    private boolean isRecording = false;
    private int width;
    private int height;
    private boolean useSemiPlanar = true;
    private byte[] yuvBuffer;
    private final MediaCodec.BufferInfo bufferInfo = new MediaCodec.BufferInfo();

    public synchronized boolean start(String outputPath, int reqWidth, int reqHeight, int fps, int bitRate) {
        if (isRecording) return false;
        width = reqWidth & ~1;
        height = reqHeight & ~1;
        if (width < 16 || height < 16) return false;

        try {
            MediaCodecInfo codecInfo = selectCodec(MIME_TYPE);
            int colorFormat = selectColorFormat(codecInfo, MIME_TYPE);
            if (colorFormat == 0) {
                Log.e(TAG, "No supported YUV420 color format found.");
                return false;
            }
            useSemiPlanar = (colorFormat == MediaCodecInfo.CodecCapabilities.COLOR_FormatYUV420SemiPlanar);

            MediaFormat format = MediaFormat.createVideoFormat(MIME_TYPE, width, height);
            format.setInteger(MediaFormat.KEY_COLOR_FORMAT, colorFormat);
            format.setInteger(MediaFormat.KEY_BIT_RATE, bitRate);
            format.setInteger(MediaFormat.KEY_FRAME_RATE, fps);
            format.setInteger(MediaFormat.KEY_I_FRAME_INTERVAL, 1);

            encoder = codecInfo != null
                ? MediaCodec.createByCodecName(codecInfo.getName())
                : MediaCodec.createEncoderByType(MIME_TYPE);
            encoder.configure(format, null, null, MediaCodec.CONFIGURE_FLAG_ENCODE);
            encoder.start();

            muxer = new MediaMuxer(outputPath, MediaMuxer.OutputFormat.MUXER_OUTPUT_MPEG_4);
            trackIndex = -1;
            muxerStarted = false;
            yuvBuffer = new byte[width * height * 3 / 2];
            isRecording = true;
            return true;
        } catch (Exception e) {
            Log.e(TAG, "Failed to start MediaCodec recorder", e);
            releaseResources();
            return false;
        }
    }

    public synchronized void encodeFrame(byte[] rgba, long presentationTimeUs) {
        if (!isRecording || encoder == null || rgba == null) return;
        if (rgba.length < width * height * 4) return;

        try {
            rgbaToYuv420Flipped(rgba, yuvBuffer, width, height, useSemiPlanar);
            int inputIndex = encoder.dequeueInputBuffer(10000);
            if (inputIndex >= 0) {
                ByteBuffer inputBuffer = encoder.getInputBuffer(inputIndex);
                if (inputBuffer != null) {
                    inputBuffer.clear();
                    inputBuffer.put(yuvBuffer);
                }
                encoder.queueInputBuffer(inputIndex, 0, yuvBuffer.length, presentationTimeUs, 0);
            }
            drainEncoder(false);
        } catch (Exception e) {
            Log.e(TAG, "Error encoding frame", e);
        }
    }

    public synchronized void stop() {
        if (!isRecording) return;
        isRecording = false;
        try {
            int inputIndex = encoder.dequeueInputBuffer(10000);
            if (inputIndex >= 0) {
                encoder.queueInputBuffer(inputIndex, 0, 0, 0, MediaCodec.BUFFER_FLAG_END_OF_STREAM);
            }
            drainEncoder(true);
        } catch (Exception e) {
            Log.e(TAG, "Error stopping recorder", e);
        } finally {
            releaseResources();
        }
    }

    private void drainEncoder(boolean endOfStream) {
        while (encoder != null) {
            int outputIndex = encoder.dequeueOutputBuffer(bufferInfo, endOfStream ? 10000 : 0);
            if (outputIndex == MediaCodec.INFO_TRY_AGAIN_LATER) {
                if (!endOfStream) break;
            } else if (outputIndex == MediaCodec.INFO_OUTPUT_FORMAT_CHANGED) {
                if (!muxerStarted && muxer != null) {
                    MediaFormat newFormat = encoder.getOutputFormat();
                    trackIndex = muxer.addTrack(newFormat);
                    muxer.start();
                    muxerStarted = true;
                }
            } else if (outputIndex >= 0) {
                ByteBuffer encodedData = encoder.getOutputBuffer(outputIndex);
                if (encodedData != null && (bufferInfo.flags & MediaCodec.BUFFER_FLAG_CODEC_CONFIG) == 0
                        && bufferInfo.size > 0 && muxerStarted && muxer != null) {
                    encodedData.position(bufferInfo.offset);
                    encodedData.limit(bufferInfo.offset + bufferInfo.size);
                    muxer.writeSampleData(trackIndex, encodedData, bufferInfo);
                }
                encoder.releaseOutputBuffer(outputIndex, false);
                if ((bufferInfo.flags & MediaCodec.BUFFER_FLAG_END_OF_STREAM) != 0) {
                    break;
                }
            }
        }
    }

    private void releaseResources() {
        try {
            if (encoder != null) {
                encoder.stop();
                encoder.release();
            }
        } catch (Exception ignored) {}
        encoder = null;

        try {
            if (muxer != null) {
                if (muxerStarted) muxer.stop();
                muxer.release();
            }
        } catch (Exception ignored) {}
        muxer = null;
        muxerStarted = false;
        trackIndex = -1;
        yuvBuffer = null;
    }

    private static MediaCodecInfo selectCodec(String mimeType) {
        MediaCodecList list = new MediaCodecList(MediaCodecList.REGULAR_CODECS);
        for (MediaCodecInfo info : list.getCodecInfos()) {
            if (!info.isEncoder()) continue;
            for (String type : info.getSupportedTypes()) {
                if (type.equalsIgnoreCase(mimeType)) return info;
            }
        }
        return null;
    }

    private static int selectColorFormat(MediaCodecInfo codecInfo, String mimeType) {
        if (codecInfo == null) return MediaCodecInfo.CodecCapabilities.COLOR_FormatYUV420SemiPlanar;
        MediaCodecInfo.CodecCapabilities caps = codecInfo.getCapabilitiesForType(mimeType);
        boolean hasPlanar = false;
        for (int cf : caps.colorFormats) {
            if (cf == MediaCodecInfo.CodecCapabilities.COLOR_FormatYUV420SemiPlanar) return cf;
            if (cf == MediaCodecInfo.CodecCapabilities.COLOR_FormatYUV420Planar) hasPlanar = true;
        }
        return hasPlanar ? MediaCodecInfo.CodecCapabilities.COLOR_FormatYUV420Planar : 0;
    }

    private static void rgbaToYuv420Flipped(byte[] rgba, byte[] yuv, int width, int height, boolean semiPlanar) {
        int frameSize = width * height;
        int yIndex = 0;
        int uvIndex = frameSize;
        int uIndex = frameSize;
        int vIndex = frameSize + (frameSize / 4);

        for (int j = 0; j < height; j++) {
            int srcRow = (height - 1 - j) * width * 4;
            for (int i = 0; i < width; i++) {
                int p = srcRow + i * 4;
                int r = rgba[p] & 0xFF;
                int g = rgba[p + 1] & 0xFF;
                int b = rgba[p + 2] & 0xFF;

                int y = ((66 * r + 129 * g + 25 * b + 128) >> 8) + 16;
                yuv[yIndex++] = (byte) Math.max(0, Math.min(255, y));

                if ((j & 1) == 0 && (i & 1) == 0) {
                    int u = ((-38 * r - 74 * g + 112 * b + 128) >> 8) + 128;
                    int v = ((112 * r - 94 * g - 18 * b + 128) >> 8) + 128;
                    byte uByte = (byte) Math.max(0, Math.min(255, u));
                    byte vByte = (byte) Math.max(0, Math.min(255, v));
                    if (semiPlanar) {
                        yuv[uvIndex++] = uByte;
                        yuv[uvIndex++] = vByte;
                    } else {
                        yuv[uIndex++] = uByte;
                        yuv[vIndex++] = vByte;
                    }
                }
            }
        }
    }
}
