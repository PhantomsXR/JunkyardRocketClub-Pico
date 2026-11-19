package com.phantomlab.xrobserver.recording;

import android.content.ContentResolver;
import android.content.ContentValues;
import android.content.Context;
import android.net.Uri;
import android.os.Environment;
import android.provider.MediaStore;
import java.io.*;

// Android 10+ scoped storage: the app adds only the clip the user just recorded.
public final class ObserverGallery {
    public static String save(Context context,String path,String album) throws IOException {
        if(album==null||!album.matches("[A-Za-z0-9 _-]{1,64}"))throw new IOException("Invalid gallery album");
        File file=new File(path).getCanonicalFile();boolean allowed=false;
        for(File base:new File[]{context.getExternalFilesDir(null),context.getFilesDir()})
            if(base!=null&&file.getPath().startsWith(new File(base,"Highlights").getCanonicalPath()+File.separator))allowed=true;
        if(!allowed||!file.isFile()||!file.getName().matches("[A-Za-z0-9_-]+\\.mp4"))throw new IOException("Invalid observer video");
        ContentResolver resolver=context.getContentResolver();ContentValues values=new ContentValues();
        values.put(MediaStore.Video.Media.DISPLAY_NAME,file.getName());values.put(MediaStore.Video.Media.MIME_TYPE,"video/mp4");
        values.put(MediaStore.Video.Media.RELATIVE_PATH,Environment.DIRECTORY_MOVIES+"/"+album);values.put(MediaStore.Video.Media.IS_PENDING,1);
        Uri item=resolver.insert(MediaStore.Video.Media.EXTERNAL_CONTENT_URI,values);if(item==null)throw new IOException("Cannot create gallery video");
        try {
            try(InputStream in=new FileInputStream(file);OutputStream out=resolver.openOutputStream(item,"w")) {
                if(out==null)throw new IOException("Cannot write gallery video");byte[] buffer=new byte[65536];int count;
                while((count=in.read(buffer))!=-1)out.write(buffer,0,count);
            }
            values.clear();values.put(MediaStore.Video.Media.IS_PENDING,0);if(resolver.update(item,values,null,null)!=1)throw new IOException("Cannot commit gallery video");return item.toString();
        } catch(Exception error) {
            resolver.delete(item,null,null);throw new IOException("Cannot save observer video",error);
        }
    }
}
