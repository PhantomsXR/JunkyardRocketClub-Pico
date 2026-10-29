package com.jrc;
import android.app.Activity;
import android.content.*;
import android.database.Cursor;
import android.database.MatrixCursor;
import android.net.Uri;
import android.os.ParcelFileDescriptor;
import android.provider.OpenableColumns;
import java.io.*;

// Read-only, unexported provider. Only committed files in the app's Highlights folder.
public final class HighlightShare extends ContentProvider {
    public static void share(final Activity activity,String path) throws IOException {
        File file=new File(path).getCanonicalFile();
        boolean allowed=false;
        for(File base:new File[]{activity.getExternalFilesDir(null),activity.getFilesDir()})if(base!=null&&file.getPath().startsWith(new File(base,"Highlights").getCanonicalPath()+File.separator))allowed=true;
        if(!allowed||!file.isFile())throw new IOException("File outside highlights folder");
        final Uri uri=new Uri.Builder().scheme("content").authority(activity.getPackageName()+".jrc.highlights").appendPath(file.getName()).build();
        activity.runOnUiThread(()->{Intent intent=new Intent(Intent.ACTION_SEND);intent.setType(file.getName().endsWith(".png")?"image/png":"video/mp4");intent.putExtra(Intent.EXTRA_STREAM,uri);intent.setClipData(ClipData.newRawUri("Highlight",uri));intent.addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION);activity.startActivity(Intent.createChooser(intent,"分享这次试飞"));});
    }
    private File resolve(Uri uri) throws FileNotFoundException {
        String name=uri.getLastPathSegment();if(name==null||!name.matches("JRC-[A-Za-z0-9._-]+\\.(png|mp4)")||name.contains(".partial"))throw new FileNotFoundException();
        for(File base:new File[]{getContext().getExternalFilesDir(null),getContext().getFilesDir()})if(base!=null){File file=new File(new File(base,"Highlights"),name);if(file.isFile())return file;}
        throw new FileNotFoundException();
    }
    @Override public boolean onCreate(){return true;}
    @Override public String getType(Uri uri){return uri.toString().endsWith(".png")?"image/png":"video/mp4";}
    @Override public Cursor query(Uri uri,String[] projection,String selection,String[] args,String order){
        try{File f=resolve(uri);String[] columns=projection!=null?projection:new String[]{OpenableColumns.DISPLAY_NAME,OpenableColumns.SIZE};MatrixCursor cursor=new MatrixCursor(columns);Object[] values=new Object[columns.length];for(int i=0;i<columns.length;i++)values[i]=OpenableColumns.DISPLAY_NAME.equals(columns[i])?f.getName():OpenableColumns.SIZE.equals(columns[i])?f.length():null;cursor.addRow(values);return cursor;}catch(IOException e){return null;}
    }
    @Override public ParcelFileDescriptor openFile(Uri uri,String mode) throws FileNotFoundException{if(!"r".equals(mode))throw new FileNotFoundException("Read only");return ParcelFileDescriptor.open(resolve(uri),ParcelFileDescriptor.MODE_READ_ONLY);}
    @Override public Uri insert(Uri uri,ContentValues values){throw new UnsupportedOperationException();}
    @Override public int delete(Uri uri,String where,String[] args){throw new UnsupportedOperationException();}
    @Override public int update(Uri uri,ContentValues values,String where,String[] args){throw new UnsupportedOperationException();}
}
