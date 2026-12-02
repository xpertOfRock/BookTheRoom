import { useEffect, useState } from "react";
import { useSearchParams } from "react-router-dom";
import HotelFilters from "../../components/hotel/subcomponents/Hotels/HotelFilters";
import Card from "../../components/hotel/subcomponents/Hotels/Card";
import ListingLayout from "../../components/ui/ListingLayout";
import useDebounce from "../../hooks/useDebounce";
import { fetchHotels } from "../../services/hotels";

const SORT_OPTIONS = [
  { value: "id", label: "Newest" },
  { value: "name", label: "Name" },
  { value: "rating", label: "Hotel class" },
];

const EMPTY_FILTERS = { countries: [], ratings: [] };

function Hotels() {
  // ?search= and ?country= come from the search box on the home page.
  const [searchParams] = useSearchParams();
  const [search, setSearch] = useState(searchParams.get("search") ?? "");
  const [sortItem, setSortItem] = useState("id");
  const [sortOrder, setSortOrder] = useState("desc");
  const [itemsCount, setItemsCount] = useState(12);
  const [filterBy, setFilterBy] = useState(() => {
    const country = searchParams.get("country");
    return country ? { ...EMPTY_FILTERS, countries: [country] } : EMPTY_FILTERS;
  });

  const [hotels, setHotels] = useState([]);
  const [loading, setLoading] = useState(true);
  const [loadError, setLoadError] = useState(false);
  const [reloadKey, setReloadKey] = useState(0);
  const debouncedSearch = useDebounce(search);

  useEffect(() => {
    let cancelled = false;
    setLoading(true);
    setLoadError(false);

    // fetchHotels returns undefined when the request failed (it logs the error itself).
    fetchHotels({ search: debouncedSearch, sortItem, sortOrder, itemsCount, ...filterBy })
      .then((response) => {
        if (cancelled) return;
        setHotels(response || []);
        setLoadError(response === undefined);
      })
      .catch(() => !cancelled && setLoadError(true))
      .finally(() => !cancelled && setLoading(false));

    // Ignore responses of outdated requests (fast typing / filter clicks).
    return () => {
      cancelled = true;
    };
  }, [debouncedSearch, sortItem, sortOrder, itemsCount, filterBy, reloadKey]);

  const activeFilters = [
    ...filterBy.countries.map((c) => ({
      key: `country-${c}`,
      label: c,
      onRemove: () => setFilterBy((f) => ({ ...f, countries: f.countries.filter((x) => x !== c) })),
    })),
    ...filterBy.ratings.map((r) => ({
      key: `rating-${r}`,
      label: `${r} ★`,
      onRemove: () => setFilterBy((f) => ({ ...f, ratings: f.ratings.filter((x) => x !== r) })),
    })),
  ];

  const resetFilters = () => {
    setSearch("");
    setFilterBy(EMPTY_FILTERS);
  };

  const visibleHotels = hotels.slice(0, itemsCount);

  return (
    <ListingLayout
      title="Hotels"
      subtitle="Compare hotels, pick a room and book it in a few clicks."
      filters={<HotelFilters filter={filterBy} setFilter={setFilterBy} />}
      search={search}
      onSearchChange={setSearch}
      searchPlaceholder="Hotel name, city or country"
      sortOptions={SORT_OPTIONS}
      sortItem={sortItem}
      onSortItemChange={setSortItem}
      sortOrder={sortOrder}
      onSortOrderChange={setSortOrder}
      pageSize={itemsCount}
      onPageSizeChange={setItemsCount}
      activeFilters={activeFilters}
      onResetFilters={resetFilters}
      loading={loading}
      loadError={loadError}
      onRetry={() => setReloadKey((k) => k + 1)}
      itemCount={visibleHotels.length}
      emptyTitle="No hotels match your search"
    >
      {visibleHotels.map((hotel) => (
        <Card
          key={hotel.id}
          id={hotel.id}
          name={hotel.name}
          preview={hotel.preview}
          rating={hotel.rating}
          address={hotel.address}
          userScore={hotel.userScore}
        />
      ))}
    </ListingLayout>
  );
}

export default Hotels;
