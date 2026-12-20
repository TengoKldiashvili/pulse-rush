import AppKit
import CoreGraphics
let output=CommandLine.arguments[1],asphalt=CommandLine.arguments[2]
let n=1024
func col(_ hex:UInt32,_ alpha:CGFloat=1)->CGColor{CGColor(red:CGFloat((hex>>16)&255)/255,green:CGFloat((hex>>8)&255)/255,blue:CGFloat(hex&255)/255,alpha:alpha)}
let ctx=CGContext(data:nil,width:n,height:n,bitsPerComponent:8,bytesPerRow:n*4,space:CGColorSpaceCreateDeviceRGB(),bitmapInfo:CGImageAlphaInfo.premultipliedLast.rawValue)!
ctx.translateBy(x:0,y:1024);ctx.scaleBy(x:1,y:-1)
ctx.setFillColor(col(0x0B132B));ctx.fill(CGRect(x:0,y:0,width:1024,height:1024))
let texture=NSImage(contentsOfFile:asphalt)!.cgImage(forProposedRect:nil,context:nil,hints:nil)!
ctx.saveGState();ctx.clip(to:CGRect(x:188,y:0,width:648,height:1024));ctx.draw(texture,in:CGRect(x:0,y:0,width:1024,height:1024));ctx.setFillColor(col(0x18222C,0.25));ctx.fill(CGRect(x:188,y:0,width:648,height:1024));ctx.restoreGState()
for x in [158,836] {
 ctx.setFillColor(col(0x090F17));ctx.fill(CGRect(x:x+12,y:0,width:36,height:1024))
 ctx.setFillColor(col(0x747F83));ctx.fill(CGRect(x:x,y:0,width:30,height:1024))
 ctx.setFillColor(col(0x46535C));ctx.fill(CGRect(x:x+23,y:0,width:7,height:1024))
 for y in stride(from:0,to:1024,by:128){ctx.setFillColor(col(0x1C2541));ctx.fill(CGRect(x:x,y:y,width:30,height:5))}
}
func tri(_ a:CGPoint,_ b:CGPoint,_ c:CGPoint,_ color:CGColor){let p=CGMutablePath();p.move(to:a);p.addLine(to:b);p.addLine(to:c);p.closeSubpath();ctx.addPath(p);ctx.setFillColor(color);ctx.fillPath()}
tri(CGPoint(x:360,y:783),CGPoint(x:530,y:220),CGPoint(x:697,y:783),col(0x070D15,0.7))
tri(CGPoint(x:347,y:760),CGPoint(x:512,y:200),CGPoint(x:677,y:760),col(0x005D7D))
tri(CGPoint(x:370,y:736),CGPoint(x:512,y:255),CGPoint(x:512,y:590),col(0x009DD6))
tri(CGPoint(x:512,y:255),CGPoint(x:654,y:736),CGPoint(x:512,y:590),col(0x00BFFF))
tri(CGPoint(x:654,y:736),CGPoint(x:370,y:736),CGPoint(x:512,y:590),col(0x0083B4))
tri(CGPoint(x:486,y:682),CGPoint(x:512,y:460),CGPoint(x:538,y:682),col(0x004E72))
ctx.setFillColor(col(0x00BFFF,0.25));ctx.fill(CGRect(x:500,y:763,width:24,height:70))
let png=NSBitmapImageRep(cgImage:ctx.makeImage()!).representation(using:.png,properties:[:])!
try! png.write(to:URL(fileURLWithPath:output))
