package com.aethervault.mobile

import android.app.Application
import coil.ImageLoader
import coil.ImageLoaderFactory
import com.aethervault.catalog.constants.MtgConstants
import com.aethervault.domain.DomainGraph
import com.aethervault.domain.createDomainGraph
import dagger.hilt.android.HiltAndroidApp
import okhttp3.OkHttpClient
import java.io.File
import javax.inject.Inject
import javax.inject.Singleton
import dagger.Module
import dagger.Provides
import dagger.hilt.InstallIn
import dagger.hilt.components.SingletonComponent

@HiltAndroidApp
class AetherVaultApp : Application(), ImageLoaderFactory {
    override fun newImageLoader(): ImageLoader {
        val client = OkHttpClient.Builder()
            .addInterceptor { chain ->
                chain.proceed(
                    chain.request().newBuilder()
                        .header("User-Agent", MtgConstants.ScryfallUserAgent)
                        .header("Accept", "image/jpeg,image/png,image/*;q=0.8,*/*;q=0.5")
                        .build()
                )
            }
            .build()
        return ImageLoader.Builder(this)
            .okHttpClient(client)
            .crossfade(true)
            .build()
    }
}

@Module
@InstallIn(SingletonComponent::class)
object AppModule {
    @Provides
    @Singleton
    fun provideGraph(app: Application): DomainGraph {
        val dir = File(app.filesDir, "MTGApp")
        return createDomainGraph(dir, AndroidSqliteOpener())
    }
}
