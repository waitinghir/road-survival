// frames + sound -> mp4 (H.264, AAC), with what macOS has built in. Called by film.py
import AVFoundation
import AppKit
let a = CommandLine.arguments, files = try String(contentsOfFile: a[1], encoding: .utf8).split(separator: "\n").map(String.init), fps = Int32(a[4])!
func image(_ f: String) -> CGImage { let s = CGImageSourceCreateWithURL(URL(fileURLWithPath: f) as CFURL, nil)!; return CGImageSourceCreateImageAtIndex(s, 0, nil)! }
let first = image(files[0]), w = first.width, h = first.height
let writer = try AVAssetWriter(outputURL: URL(fileURLWithPath: a[3]), fileType: .mp4); writer.shouldOptimizeForNetworkUse = true
let video = AVAssetWriterInput(mediaType: .video, outputSettings: [AVVideoCodecKey: AVVideoCodecType.h264, AVVideoWidthKey: w, AVVideoHeightKey: h, AVVideoColorPropertiesKey: [AVVideoColorPrimariesKey: AVVideoColorPrimaries_ITU_R_709_2, AVVideoTransferFunctionKey: AVVideoTransferFunction_ITU_R_709_2, AVVideoYCbCrMatrixKey: AVVideoYCbCrMatrix_ITU_R_709_2], AVVideoCompressionPropertiesKey: [AVVideoAverageBitRateKey: 8_000_000, AVVideoProfileLevelKey: AVVideoProfileLevelH264HighAutoLevel]])
let put = AVAssetWriterInputPixelBufferAdaptor(assetWriterInput: video, sourcePixelBufferAttributes: [kCVPixelBufferPixelFormatTypeKey as String: kCVPixelFormatType_32BGRA, kCVPixelBufferWidthKey as String: w, kCVPixelBufferHeightKey as String: h])
let asset = AVURLAsset(url: URL(fileURLWithPath: a[2])), reader = try AVAssetReader(asset: asset), track = asset.tracks(withMediaType: .audio)[0]
let pcm = AVAssetReaderTrackOutput(track: track, outputSettings: [AVFormatIDKey: kAudioFormatLinearPCM]); reader.add(pcm)
let sound = AVAssetWriterInput(mediaType: .audio, outputSettings: [AVFormatIDKey: kAudioFormatMPEG4AAC, AVSampleRateKey: 44100, AVNumberOfChannelsKey: 2, AVEncoderBitRateKey: 160_000])
writer.add(video); writer.add(sound); writer.startWriting(); writer.startSession(atSourceTime: .zero); reader.startReading()
let space = CGColorSpace(name: CGColorSpace.sRGB)!, group = DispatchGroup(); var i = 0
group.enter(); video.requestMediaDataWhenReady(on: DispatchQueue(label: "v")) {
    while video.isReadyForMoreMediaData {
        if i == files.count { video.markAsFinished(); group.leave(); return }
        autoreleasepool {
            var b: CVPixelBuffer?; CVPixelBufferPoolCreatePixelBuffer(nil, put.pixelBufferPool!, &b); CVPixelBufferLockBaseAddress(b!, [])
            let c = CGContext(data: CVPixelBufferGetBaseAddress(b!), width: w, height: h, bitsPerComponent: 8, bytesPerRow: CVPixelBufferGetBytesPerRow(b!), space: space, bitmapInfo: CGImageAlphaInfo.premultipliedFirst.rawValue | CGBitmapInfo.byteOrder32Little.rawValue)!
            c.draw(image(files[i]), in: CGRect(x: 0, y: 0, width: w, height: h)); CVPixelBufferUnlockBaseAddress(b!, []); put.append(b!, withPresentationTime: CMTime(value: Int64(i), timescale: fps)); i += 1
        }
    }
}
group.enter(); sound.requestMediaDataWhenReady(on: DispatchQueue(label: "a")) { while sound.isReadyForMoreMediaData { if let s = pcm.copyNextSampleBuffer() { sound.append(s) } else { sound.markAsFinished(); group.leave(); return } } }
group.wait(); let done = DispatchSemaphore(value: 0); writer.finishWriting { done.signal() }; done.wait()
print(writer.status == .completed ? "影片好了" : "失敗：\(String(describing: writer.error))"); exit(writer.status == .completed ? 0 : 1)
